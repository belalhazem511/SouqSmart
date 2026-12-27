using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;
using Errors = SouqSmart.Domain.Localization.ErrorCodes;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// Read-back for the money routes (S11 part 5, gap group (b)): cart lines, cart coupon, cart
/// merge, checkout validation and shipping options, admin transfer confirmation, settlements,
/// payment initiation, retry, transfer proof and the payment webhook. Every state change is read
/// back with a fresh DbContext and compared with the response; every refused, conflicting,
/// replayed or tampered request is checked to leave the rows unchanged. The webhook signs its
/// bodies with the configured test-only secret and the real HMAC verifier runs.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class MoneyPersistenceTests(S11RealPostgresHost host)
{
    private const string WebhookSecret = "s11-webhook-secret";
    private const decimal Price = 25m;

    private readonly S11RealPostgresHost _host = host;

    private sealed record Shop(TestActor Vendor, TestActor Customer, Guid CompanyId, Guid OfferId, Guid InventoryId);

    private static DateTimeOffset Now => DateTimeOffset.UtcNow;

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode expected, string because)
    {
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, "{0}: {1}", because, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static string Sha256Hex(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static string Sign(string timestamp, string body)
    {
        var mac = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(WebhookSecret),
            Encoding.UTF8.GetBytes(timestamp + "." + body));
        return Convert.ToHexString(mac).ToLowerInvariant();
    }

    private static string WebhookBody(string eventId, string type, Guid? paymentId, decimal? amount, string? providerReference = null) =>
        JsonSerializer.Serialize(new
        {
            eventId,
            type,
            paymentId,
            amount,
            currency = "EGP",
            providerReference,
        });

    private async Task<Shop> SeedShopAsync(int stock = 10)
    {
        var (vendor, companyId) = await _host.CompanyAsync();
        var customer = await _host.ActorAsync([RoleCodes.Customer]);
        var tag = Guid.NewGuid().ToString("N");
        var now = Now;

        await using var db = _host.CreateContext();
        await db.Companies.Where(c => c.Id == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CompanyStatus.Approved));

        var category = Category.Create(null, $"money-cat-{tag}"[..30], "تصنيف", "Category", null, null, null, 0, now);
        db.Categories.Add(category);
        var product = Product.Create($"money-prod-{tag}"[..40], "منتج", $"Money product {tag[..8]}", "وصف", "Short",
            "وصف كامل", "Full description", null, category.Id, companyId, now);
        product.Publish(hasActiveVariant: true, hasPrimaryImage: true, now);
        db.Products.Add(product);
        var variant = ProductVariant.Create(product.Id, $"MON-{tag}"[..20], "افتراضي", "Default",
            null, null, null, null, null, null, true, now);
        db.ProductVariants.Add(variant);
        await db.SaveChangesAsync();

        var offer = SellerOffer.Create(product.Id, variant.Id, companyId, Price, null, 1, null, null, null, true, now);
        db.SellerOffers.Add(offer);
        var inventory = Inventory.Create(offer.Id, companyId, variant.Id, stock, 1, now);
        db.Inventories.Add(inventory);
        db.InventoryTransactions.Add(InventoryTransaction.ForHold(
            inventory.Id, offer.Id, InventoryTransactionType.StockIn, stock, stock, null, now, "Opening stock"));
        await db.SaveChangesAsync();

        return new Shop(vendor, customer, companyId, offer.Id, inventory.Id);
    }

    private HttpClient GuestClient(string guestToken)
    {
        var client = _host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Origin", S11RealPostgresHost.SpaOrigin);
        client.DefaultRequestHeaders.Add("Cookie", $"ss_cart={guestToken}");
        return client;
    }

    private HttpClient CustomerClientWithGuest(TestActor actor, string guestToken)
    {
        var client = _host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Origin", S11RealPostgresHost.SpaOrigin);
        client.DefaultRequestHeaders.Add("Cookie", $"ss_session={actor.RawToken}; ss_csrf={actor.Csrf}; ss_cart={guestToken}");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", actor.Csrf);
        return client;
    }

    private async Task<JsonElement> AddToCartAsync(TestActor customer, Guid offerId, int quantity)
    {
        var added = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/cart/items",
            new { offerId, quantity, replace = false });
        return await JsonAsync(added, HttpStatusCode.OK, "cart add");
    }

    private async Task<(Guid OrderId, Guid GroupId, Guid PaymentId, Guid VendorOrderId)> PlaceOrderAsync(
        TestActor customer, Guid offerId, int quantity, string method)
    {
        await AddToCartAsync(customer, offerId, quantity);

        var confirm = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/checkout/confirm",
            new { paymentMethod = method, expectedGrandTotal = 0m }, idempotencyKey: Guid.NewGuid().ToString("N"));
        var body = await JsonAsync(confirm, HttpStatusCode.OK, "checkout confirm " + method);
        var orderId = body.GetProperty("orderId").GetGuid();
        var vendorOrderId = body.GetProperty("vendorOrders")[0].GetProperty("id").GetGuid();
        var groupId = body.GetProperty("paymentGroupId").GetGuid();

        await using var db = _host.CreateContext();
        var payment = await db.Payments.AsNoTracking()
            .SingleAsync(p => p.PaymentGroupId == groupId && p.Method == Enum.Parse<PaymentMethod>(method));
        return (orderId, groupId, payment.Id, vendorOrderId);
    }

    private async Task<HttpResponseMessage> SendWebhookAsync(string provider, string body, string? signature, string? timestamp)
    {
        var client = _host.Anonymous();
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/webhooks/payments/{provider}")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };

        if (signature is not null)
        {
            request.Headers.Add("X-Payment-Signature", signature);
        }

        if (timestamp is not null)
        {
            request.Headers.Add("X-Payment-Timestamp", timestamp);
        }

        return await client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> SendSignedWebhookAsync(string provider, string body, DateTimeOffset when)
    {
        var timestamp = when.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        return await SendWebhookAsync(provider, body, Sign(timestamp, body), timestamp);
    }

    private static int UnixNow() => (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    // ---------------------------------------------------------------------------------------------
    // Cart lines
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Cart_lines_can_be_updated_removed_and_refusals_leave_the_rows_unchanged()
    {
        var shop = await SeedShopAsync();
        var added = await AddToCartAsync(shop.Customer, shop.OfferId, 1);
        var cartId = added.GetProperty("id").GetGuid();
        var itemId = added.GetProperty("groups")[0].GetProperty("items")[0].GetProperty("id").GetGuid();

        await using (var db = _host.CreateContext())
        {
            var row = await db.CartItems.AsNoTracking().SingleAsync(i => i.Id == itemId);
            row.Quantity.Should().Be(1);
            row.UnitPriceSnapshot.Should().Be(Price);
        }

        // PATCH stores the absolute quantity and the response equals the row.
        var patched = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Patch, $"/api/v1/cart/items/{itemId}",
            new { quantity = 3 });
        var patchedBody = await JsonAsync(patched, HttpStatusCode.OK, "patch cart line");
        patchedBody.GetProperty("groups")[0].GetProperty("items")[0].GetProperty("quantity").GetInt32().Should().Be(3);
        patchedBody.GetProperty("summary").GetProperty("subtotal").GetProperty("amount").GetDecimal().Should().Be(75m);

        await using (var db = _host.CreateContext())
        {
            var row = await db.CartItems.AsNoTracking().SingleAsync(i => i.Id == itemId);
            row.Quantity.Should().Be(3, "the stored quantity equals the response");
            row.UnitPriceSnapshot.Should().Be(Price);
        }

        // A quantity above the available stock is refused (409 OUT_OF_STOCK) and the row is unchanged.
        var tooMany = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Patch, $"/api/v1/cart/items/{itemId}",
            new { quantity = 999 });
        tooMany.StatusCode.Should().Be(HttpStatusCode.Conflict, await tooMany.Content.ReadAsStringAsync());
        (await S11Http.CodeOf(tooMany)).Should().Be(Errors.OutOfStock);

        var zero = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Patch, $"/api/v1/cart/items/{itemId}",
            new { quantity = 0 });
        zero.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Another customer cannot touch the line: PATCH is 404, DELETE is the same 204 as a missing row.
        var other = await _host.ActorAsync([RoleCodes.Customer]);
        await AddToCartAsync(other, shop.OfferId, 1);
        var foreignPatch = await S11Http.SendAsync(other.Client, HttpMethod.Patch, $"/api/v1/cart/items/{itemId}",
            new { quantity = 1 });
        foreignPatch.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var foreignDelete = await S11Http.SendAsync(other.Client, HttpMethod.Delete, $"/api/v1/cart/items/{itemId}");
        foreignDelete.StatusCode.Should().Be(HttpStatusCode.NoContent, "ownership is not probed by a different answer");

        await using (var db = _host.CreateContext())
        {
            (await db.CartItems.AsNoTracking().SingleAsync(i => i.Id == itemId)).Quantity
                .Should().Be(3, "refused and foreign requests leave the row unchanged");
            (await db.CartItems.AsNoTracking().CountAsync(i => i.CartId == cartId)).Should().Be(1);
        }

        // DELETE removes the line; a second DELETE is the same 204 and changes nothing.
        var deleted = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Delete, $"/api/v1/cart/items/{itemId}");
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);

        await using (var db = _host.CreateContext())
        {
            (await db.CartItems.AsNoTracking().CountAsync(i => i.Id == itemId)).Should().Be(0, "the line is gone from the database");
            (await db.CartItems.AsNoTracking().CountAsync(i => i.CartId == cartId)).Should().Be(0);
        }

        var again = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Delete, $"/api/v1/cart/items/{itemId}");
        again.StatusCode.Should().Be(HttpStatusCode.NoContent, "a missing line is already removed");

        await using (var db = _host.CreateContext())
        {
            (await db.CartItems.AsNoTracking().CountAsync(i => i.Id == itemId)).Should().Be(0);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Cart coupon
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Cart_coupon_is_applied_replaced_refused_and_removed_in_postgresql()
    {
        var shop = await SeedShopAsync();
        var now = Now;
        var saved = Coupon.Create("SAVE10", CouponDiscountType.Percentage, 10m, null, 0m, 5, null, null, now);
        var second = Coupon.Create("SAVE20", CouponDiscountType.FixedAmount, 20m, null, 0m, 5, null, null, now);
        var expired = Coupon.Create("OLD", CouponDiscountType.Percentage, 10m, null, 0m, 5, null, now.AddMinutes(-5), now);

        await using (var db = _host.CreateContext())
        {
            db.Coupons.AddRange(saved, second, expired);
            await db.SaveChangesAsync();
        }

        var added = await AddToCartAsync(shop.Customer, shop.OfferId, 2);
        var cartId = added.GetProperty("id").GetGuid();

        // Unknown code: 409 COUPON_INVALID, no coupon stored.
        var unknown = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/cart/apply-coupon",
            new { code = "NOPE" });
        unknown.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(unknown)).Should().Be(Errors.CouponInvalid);

        // Expired code: 409 COUPON_EXPIRED, no coupon stored.
        var old = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/cart/apply-coupon",
            new { code = "old" });
        old.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(old)).Should().Be(Errors.CouponExpired);

        await using (var db = _host.CreateContext())
        {
            (await db.Carts.AsNoTracking().SingleAsync(c => c.Id == cartId)).CouponId
                .Should().BeNull("a refused coupon must not be stored");
        }

        // Valid code (lower case is normalised): the coupon id is stored and the response equals it.
        var applied = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/cart/apply-coupon",
            new { code = "save10" });
        var body = await JsonAsync(applied, HttpStatusCode.OK, "apply coupon");
        body.GetProperty("coupon").GetProperty("code").GetString().Should().Be("SAVE10");
        body.GetProperty("coupon").GetProperty("discount").GetProperty("amount").GetDecimal().Should().Be(5m);
        body.GetProperty("summary").GetProperty("discount").GetProperty("amount").GetDecimal().Should().Be(5m);
        body.GetProperty("summary").GetProperty("grandTotal").GetProperty("amount").GetDecimal().Should().Be(45m);

        await using (var db = _host.CreateContext())
        {
            (await db.Carts.AsNoTracking().SingleAsync(c => c.Id == cartId)).CouponId
                .Should().Be(saved.Id, "the stored cart points at the coupon row");
            (await db.Coupons.AsNoTracking().SingleAsync(c => c.Id == saved.Id)).RedeemedCount
                .Should().Be(0, "applying a coupon in the cart never redeems it");
            (await db.CouponUsages.AsNoTracking().CountAsync()).Should().Be(0);
        }

        // The same code again is idempotent; a different code is refused (one coupon per cart).
        var sameAgain = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/cart/apply-coupon",
            new { code = "SAVE10" });
        await JsonAsync(sameAgain, HttpStatusCode.OK, "re-apply the same coupon");

        var different = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/cart/apply-coupon",
            new { code = "SAVE20" });
        different.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(different)).Should().Be(Errors.CouponNotStackable);

        await using (var db = _host.CreateContext())
        {
            (await db.Carts.AsNoTracking().SingleAsync(c => c.Id == cartId)).CouponId
                .Should().Be(saved.Id, "the first coupon stays and the second is never stored");
        }

        // DELETE removes the stored coupon; a second DELETE changes nothing.
        var removed = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Delete, "/api/v1/cart/coupon");
        var removedBody = await JsonAsync(removed, HttpStatusCode.OK, "remove coupon");
        removedBody.GetProperty("coupon").ValueKind.Should().Be(JsonValueKind.Null);
        removedBody.GetProperty("summary").GetProperty("grandTotal").GetProperty("amount").GetDecimal().Should().Be(50m);

        await using (var db = _host.CreateContext())
        {
            (await db.Carts.AsNoTracking().SingleAsync(c => c.Id == cartId)).CouponId
                .Should().BeNull("the stored coupon is cleared");
        }

        var removedAgain = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Delete, "/api/v1/cart/coupon");
        var removedAgainBody = await JsonAsync(removedAgain, HttpStatusCode.OK, "remove coupon again");
        removedAgainBody.GetProperty("coupon").ValueKind.Should().Be(JsonValueKind.Null);

        // Anonymous callers are refused and never write.
        var anonymous = _host.Anonymous();
        (await S11Http.SendAsync(anonymous, HttpMethod.Post, "/api/v1/cart/apply-coupon", new { code = "SAVE10" }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await S11Http.SendAsync(anonymous, HttpMethod.Delete, "/api/v1/cart/coupon"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        await using (var db = _host.CreateContext())
        {
            (await db.Carts.AsNoTracking().SingleAsync(c => c.Id == cartId)).CouponId.Should().BeNull();
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Cart merge
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Cart_merge_moves_guest_lines_once_and_marks_the_guest_cart_converted()
    {
        var shop = await SeedShopAsync(stock: 30);

        // A guest adds 2 units under a raw token; only the hash is stored.
        var guestToken = "guest-" + Guid.NewGuid().ToString("N");
        var guestClient = GuestClient(guestToken);
        var guestAdded = await S11Http.SendAsync(guestClient, HttpMethod.Post, "/api/v1/cart/items",
            new { offerId = shop.OfferId, quantity = 2, replace = false });
        await JsonAsync(guestAdded, HttpStatusCode.OK, "guest cart add");

        var user = await _host.ActorAsync([RoleCodes.Customer]);
        await AddToCartAsync(user, shop.OfferId, 1);

        var mergeClient = CustomerClientWithGuest(user, guestToken);

        // Unknown strategy is a validation error and writes nothing.
        var bad = await S11Http.SendAsync(mergeClient, HttpMethod.Post, "/api/v1/cart/merge", new { strategy = "Bogus" });
        bad.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Anonymous callers cannot merge (the command requires a session).
        (await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/cart/merge", new { strategy = "Sum" }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var merged = await S11Http.SendAsync(mergeClient, HttpMethod.Post, "/api/v1/cart/merge", new { strategy = "Sum" });
        var body = await JsonAsync(merged, HttpStatusCode.OK, "merge guest cart");
        body.GetProperty("groups")[0].GetProperty("items")[0].GetProperty("quantity").GetInt32()
            .Should().Be(3, "Sum adds the guest quantity to the user line");
        var userCartId = body.GetProperty("id").GetGuid();

        await using (var db = _host.CreateContext())
        {
            var guest = await db.Carts.AsNoTracking().SingleAsync(c => c.GuestTokenHash == SouqSmart.Application.Features.Shopping.CartTokens.Hash(guestToken));
            guest.Status.Should().Be(CartStatus.Converted, "the guest cart is claimed exactly once");
            guest.UserAccountId.Should().BeNull("a guest cart never changes owner");

            var userItems = await db.CartItems.AsNoTracking().Where(i => i.CartId == userCartId).ToArrayAsync();
            userItems.Should().ContainSingle("one line per offer");
            userItems[0].Quantity.Should().Be(3);
            userItems[0].SellerOfferId.Should().Be(shop.OfferId);
            userItems[0].UnitPriceSnapshot.Should().Be(Price);
        }

        // A second merge of the same guest cart changes nothing.
        var secondMerge = await S11Http.SendAsync(mergeClient, HttpMethod.Post, "/api/v1/cart/merge", new { strategy = "Sum" });
        await JsonAsync(secondMerge, HttpStatusCode.OK, "second merge");
        await using (var db = _host.CreateContext())
        {
            var userItems = await db.CartItems.AsNoTracking().Where(i => i.CartId == userCartId).ToArrayAsync();
            userItems.Should().ContainSingle();
            userItems[0].Quantity.Should().Be(3, "a converted guest cart can never be merged twice");
            (await db.Carts.AsNoTracking().CountAsync(c => c.UserAccountId == user.UserId)).Should().Be(1);
        }

        // Max keeps the larger quantity; KeepUser keeps the user line.
        async Task<HttpResponseMessage> MergeWithNewGuestAsync(int guestQuantity, int userQuantity, string strategy)
        {
            var token = "guest-" + Guid.NewGuid().ToString("N");
            var added = await S11Http.SendAsync(GuestClient(token), HttpMethod.Post, "/api/v1/cart/items",
                new { offerId = shop.OfferId, quantity = guestQuantity, replace = false });
            await JsonAsync(added, HttpStatusCode.OK, "guest add for strategy");

            var actor = await _host.ActorAsync([RoleCodes.Customer]);
            await AddToCartAsync(actor, shop.OfferId, userQuantity);
            return await S11Http.SendAsync(CustomerClientWithGuest(actor, token), HttpMethod.Post, "/api/v1/cart/merge",
                new { strategy });
        }

        var max = await MergeWithNewGuestAsync(5, 2, "Max");
        var maxBody = await JsonAsync(max, HttpStatusCode.OK, "merge with Max");
        maxBody.GetProperty("groups")[0].GetProperty("items")[0].GetProperty("quantity").GetInt32().Should().Be(5);

        var keep = await MergeWithNewGuestAsync(5, 2, "KeepUser");
        var keepBody = await JsonAsync(keep, HttpStatusCode.OK, "merge with KeepUser");
        keepBody.GetProperty("groups")[0].GetProperty("items")[0].GetProperty("quantity").GetInt32().Should().Be(2);
    }

    // ---------------------------------------------------------------------------------------------
    // Checkout validation and shipping options (read-only POSTs)
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Checkout_validation_and_shipping_options_answer_without_writing_any_row()
    {
        var shop = await SeedShopAsync(stock: 4);
        var anonymous = _host.Anonymous();

        (await S11Http.SendAsync(anonymous, HttpMethod.Post, "/api/v1/checkout/validate", new { paymentMethod = "Cod" }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await S11Http.SendAsync(anonymous, HttpMethod.Post, "/api/v1/checkout/shipping-options", new { }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        await using (var db = _host.CreateContext())
        {
            db.ShippingRates.Add(ShippingRate.Create("Cairo", "Cairo", ShippingMethod.Standard, 10m, 0m, null, 1, 3, Now.AddDays(-1)));
            await db.SaveChangesAsync();
        }

        var empty = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/checkout/validate",
            new { addressId = (Guid?)null, paymentMethod = "Cod", couponCode = (string?)null });
        var emptyBody = await JsonAsync(empty, HttpStatusCode.OK, "validate with no cart");
        emptyBody.GetProperty("valid").GetBoolean().Should().BeFalse();
        emptyBody.GetProperty("blockers").EnumerateArray().Select(x => x.GetString()).Should().Contain("CART_EMPTY");

        await AddToCartAsync(shop.Customer, shop.OfferId, 2);

        await using var before = _host.CreateContext();
        var beforeCartId = (await before.Carts.AsNoTracking().SingleAsync(c => c.UserAccountId == shop.Customer.UserId)).Id;
        var beforeCounts = new
        {
            Orders = await before.Orders.AsNoTracking().CountAsync(),
            Payments = await before.Payments.AsNoTracking().CountAsync(),
            Idempotency = await before.IdempotencyRecords.AsNoTracking().CountAsync(),
            Audit = await before.AuditLogs.AsNoTracking().CountAsync(),
            Reservations = await before.InventoryReservations.AsNoTracking().CountAsync(),
            ItemQuantity = (await before.CartItems.AsNoTracking().SingleAsync(i => i.CartId == beforeCartId)).Quantity,
            OnHand = (await before.Inventories.AsNoTracking().SingleAsync(i => i.Id == shop.InventoryId)).QuantityOnHand,
            Reserved = (await before.Inventories.AsNoTracking().SingleAsync(i => i.Id == shop.InventoryId)).QuantityReserved,
        };

        var validate = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/checkout/validate",
            new { addressId = (Guid?)null, paymentMethod = "Cod", couponCode = (string?)null });
        var body = await JsonAsync(validate, HttpStatusCode.OK, "validate cart");
        body.GetProperty("valid").GetBoolean().Should().BeTrue(await validate.Content.ReadAsStringAsync());
        body.GetProperty("items").GetArrayLength().Should().Be(1);
        body.GetProperty("items")[0].GetProperty("unitPrice").GetDecimal().Should().Be(Price);
        body.GetProperty("items")[0].GetProperty("quantity").GetInt32().Should().Be(2);
        body.GetProperty("items")[0].GetProperty("lineTotal").GetDecimal().Should().Be(50m);
        body.GetProperty("totals").GetProperty("subtotal").GetDecimal().Should().Be(50m);
        body.GetProperty("totals").GetProperty("grandTotal").GetDecimal().Should().Be(50m);
        body.GetProperty("totals").GetProperty("itemCount").GetInt32().Should().Be(2);
        body.GetProperty("blockers").GetArrayLength().Should().Be(0);

        var unknownMethod = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/checkout/validate",
            new { addressId = (Guid?)null, paymentMethod = "Crypto", couponCode = (string?)null });
        unknownMethod.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var options = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/checkout/shipping-options",
            new { addressId = (Guid?)null, cartItemIds = (Guid[]?)null });
        var optionsBody = await JsonAsync(options, HttpStatusCode.OK, "shipping options");
        optionsBody.GetArrayLength().Should().Be(1);
        var option = optionsBody[0];
        option.GetProperty("method").GetString().Should().Be("Standard");
        option.GetProperty("price").GetDecimal().Should().Be(10m);
        option.GetProperty("minDays").GetInt32().Should().Be(1);
        option.GetProperty("maxDays").GetInt32().Should().Be(3);
        option.GetProperty("isFree").GetBoolean().Should().BeFalse();
        option.GetProperty("codAvailable").GetBoolean().Should().BeTrue();

        await using var after = _host.CreateContext();
        (await after.Orders.AsNoTracking().CountAsync()).Should().Be(beforeCounts.Orders, "validate never places an order");
        (await after.Payments.AsNoTracking().CountAsync()).Should().Be(beforeCounts.Payments);
        (await after.IdempotencyRecords.AsNoTracking().CountAsync()).Should().Be(beforeCounts.Idempotency);
        (await after.AuditLogs.AsNoTracking().CountAsync()).Should().Be(beforeCounts.Audit);
        (await after.InventoryReservations.AsNoTracking().CountAsync()).Should().Be(beforeCounts.Reservations, "no stock is held");
        var afterCartId = (await after.Carts.AsNoTracking().SingleAsync(c => c.UserAccountId == shop.Customer.UserId)).Id;
        afterCartId.Should().Be(beforeCartId, "validation never replaces the cart");
        var afterItem = await after.CartItems.AsNoTracking().SingleAsync(i => i.CartId == beforeCartId);
        afterItem.Quantity.Should().Be(beforeCounts.ItemQuantity);
        var afterInventory = await after.Inventories.AsNoTracking().SingleAsync(i => i.Id == shop.InventoryId);
        afterInventory.QuantityOnHand.Should().Be(beforeCounts.OnHand);
        afterInventory.QuantityReserved.Should().Be(beforeCounts.Reserved);
        (await after.Carts.AsNoTracking().SingleAsync(c => c.UserAccountId == shop.Customer.UserId)).Status
            .Should().Be(CartStatus.Active, "the cart stays usable after validation");
    }

    // ---------------------------------------------------------------------------------------------
    // Admin confirmation of a bank transfer
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Bank_transfer_confirmation_captures_once_and_writes_payment_order_ledger_invoice_and_audit()
    {
        var shop = await SeedShopAsync(stock: 5);
        var (orderId, groupId, paymentId, vendorOrderId) = await PlaceOrderAsync(shop.Customer, shop.OfferId, 1, "BankTransfer");
        var admin = await _host.ActorAsync([RoleCodes.Admin]);

        // Without a submitted transfer reference the confirmation is refused and nothing is captured.
        var tooEarly = await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/payments/{paymentId}/confirm");
        tooEarly.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(tooEarly)).Should().Be(Errors.IllegalStateTransition);

        // The customer submits the proof; the payment stays Pending.
        var proof = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post,
            $"/api/v1/payments/{paymentId}/transfer-proof",
            new
            {
                fileAssetId = (Guid?)null,
                transferReference = "BANK-REF-1",
                transferDate = "2026-12-20",
                declaredAmount = Price,
                senderBankName = "CIB",
            }, idempotencyKey: "confirm-proof-" + Guid.NewGuid().ToString("N"));
        proof.StatusCode.Should().Be(HttpStatusCode.Accepted, await proof.Content.ReadAsStringAsync());

        // Non-admin and anonymous callers are refused.
        (await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/admin/payments/{paymentId}/confirm"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, $"/api/v1/admin/payments/{paymentId}/confirm"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/payments/{Guid.NewGuid()}/confirm"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        await using (var db = _host.CreateContext())
        {
            (await db.Payments.AsNoTracking().SingleAsync(p => p.Id == paymentId)).Status
                .Should().Be(PaymentStatus.Pending, "a refused confirmation changes nothing");
            (await db.FinancialTransactions.AsNoTracking().CountAsync(t => t.OrderId == orderId)).Should().Be(0);
            (await db.Invoices.AsNoTracking().CountAsync(i => i.OrderId == orderId)).Should().Be(0);
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TransferConfirmed")).Should().Be(0);
        }

        // Twenty concurrent confirmations: exactly one wins, every loser answers 409 and writes nothing.
        var attempts = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ =>
            admin.Client.PostAsync($"/api/v1/admin/payments/{paymentId}/confirm", null)));
        var winners = attempts.Where(r => r.StatusCode == HttpStatusCode.OK).ToArray();
        winners.Should().ContainSingle("one payment can be captured exactly once");
        attempts.Where(r => r.StatusCode != HttpStatusCode.OK)
            .Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Conflict, "every loser answers the same conflict");

        var winnerBody = await JsonAsync(winners[0], HttpStatusCode.OK, "winning confirmation");
        winnerBody.GetProperty("id").GetGuid().Should().Be(paymentId);
        winnerBody.GetProperty("orderId").GetGuid().Should().Be(orderId);
        winnerBody.GetProperty("status").GetString().Should().Be("Paid");
        winnerBody.GetProperty("method").GetString().Should().Be("BankTransfer");
        winnerBody.GetProperty("amount").GetProperty("amount").GetDecimal().Should().Be(Price);
        winnerBody.GetProperty("providerReference").GetString().Should().Be("TRANSFER:BANK-REF-1");
        winnerBody.GetProperty("receivedById").GetGuid().Should().Be(admin.UserId);
        winnerBody.GetProperty("transferReference").GetString().Should().Be("BANK-REF-1");
        winnerBody.GetProperty("refundedTotal").GetDecimal().Should().Be(0m);
        winnerBody.GetProperty("refundableRemaining").GetDecimal().Should().Be(Price);
        var responsePaidAt = winnerBody.GetProperty("paidAt").GetDateTimeOffset();

        await using (var db = _host.CreateContext())
        {
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == paymentId);
            payment.Status.Should().Be(PaymentStatus.Paid);
            payment.PaidAt.Should().NotBeNull();
            Math.Abs((payment.PaidAt!.Value - responsePaidAt).TotalMilliseconds).Should().BeLessThan(1,
                "the response paidAt is the stored row");
            payment.ReceivedById.Should().Be(admin.UserId);
            payment.ProviderReference.Should().Be("TRANSFER:BANK-REF-1");
            payment.TransferReference.Should().Be("BANK-REF-1");
            payment.Amount.Should().Be(Price);
            payment.Currency.Should().Be("EGP");

            (await db.PaymentGroups.AsNoTracking().SingleAsync(g => g.Id == groupId)).Status
                .Should().Be(PaymentGroupStatus.Paid);
            (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId)).Status
                .Should().Be(OrderStatus.Paid);
            (await db.VendorOrders.AsNoTracking().SingleAsync(v => v.Id == vendorOrderId)).Status
                .Should().Be(VendorOrderStatus.Paid);

            var sales = await db.FinancialTransactions.AsNoTracking()
                .Where(t => t.OrderId == orderId && t.Type == FinancialTransactionType.Sale).ToArrayAsync();
            sales.Should().ContainSingle("one Sale ledger row per vendor order and payment");
            sales[0].PaymentId.Should().Be(paymentId);
            sales[0].VendorOrderId.Should().Be(vendorOrderId);
            sales[0].CompanyId.Should().Be(shop.CompanyId);
            sales[0].Amount.Should().Be(Price);
            sales[0].Currency.Should().Be("EGP");
            sales[0].Description.Should().Be("PaymentCapture");

            var invoices = await db.Invoices.AsNoTracking().Where(i => i.OrderId == orderId).ToArrayAsync();
            invoices.Should().ContainSingle("one sale invoice for the order");
            invoices[0].InvoiceNumber.Should().StartWith("INV-");
            invoices[0].Status.Should().Be(InvoiceStatus.Issued);
            invoices[0].IssuedToUserId.Should().Be(shop.Customer.UserId);
            invoices[0].Subtotal.Should().Be(Price);
            invoices[0].TaxTotal.Should().Be(0m);
            invoices[0].Total.Should().Be(Price);
            invoices[0].Currency.Should().Be("EGP");

            var audits = await db.AuditLogs.AsNoTracking()
                .Where(a => a.Action == "TransferConfirmed" && a.EntityId == paymentId.ToString()).ToArrayAsync();
            audits.Should().ContainSingle("one audit row for the one winner");
            audits[0].ActorUserId.Should().Be(admin.UserId);

            var inventory = await db.Inventories.AsNoTracking().SingleAsync(i => i.Id == shop.InventoryId);
            inventory.QuantityOnHand.Should().Be(4);
            inventory.QuantityReserved.Should().Be(0);
        }

        // A confirmation after the payment is paid is refused and writes nothing more.
        var afterPaid = await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/payments/{paymentId}/confirm");
        afterPaid.StatusCode.Should().Be(HttpStatusCode.Conflict);

        await using (var db = _host.CreateContext())
        {
            (await db.FinancialTransactions.AsNoTracking().CountAsync(t => t.PaymentId == paymentId && t.Type == FinancialTransactionType.Sale))
                .Should().Be(1);
            (await db.Invoices.AsNoTracking().CountAsync(i => i.OrderId == orderId)).Should().Be(1);
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TransferConfirmed" && a.EntityId == paymentId.ToString()))
                .Should().Be(1);
        }

        _ = UnixNow();
    }

    // ---------------------------------------------------------------------------------------------
    // Admin settlement
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Settlement_draft_stores_the_ledger_totals_and_a_second_period_is_refused()
    {
        var (_, companyId) = await _host.CompanyAsync();
        var admin = await _host.ActorAsync([RoleCodes.Admin]);
        var day = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

        await using (var db = _host.CreateContext())
        {
            db.FinancialTransactions.AddRange(
                FinancialTransaction.Record(FinancialTransactionType.Sale, 100m, "EGP", day, companyId: companyId),
                FinancialTransaction.Record(FinancialTransactionType.Commission, -10m, "EGP", day, companyId: companyId),
                FinancialTransaction.Record(FinancialTransactionType.Refund, -5m, "EGP", day, companyId: companyId),
                FinancialTransaction.Record(FinancialTransactionType.Adjustment, 2m, "EGP", day, companyId: companyId));
            await db.SaveChangesAsync();
        }

        var created = await S11Http.SendAsync(admin.Client, HttpMethod.Post, "/api/v1/admin/settlements",
            new { companyId, periodFrom = "2026-12-20", periodTo = "2026-12-20" });
        var body = await JsonAsync(created, HttpStatusCode.Created, "create settlement");
        var settlementId = body.GetProperty("id").GetGuid();
        body.GetProperty("companyId").GetGuid().Should().Be(companyId);
        body.GetProperty("periodFrom").GetString().Should().Be("2026-12-20");
        body.GetProperty("periodTo").GetString().Should().Be("2026-12-20");
        body.GetProperty("status").GetString().Should().Be("Draft");
        body.GetProperty("grossSales").GetDecimal().Should().Be(100m);
        body.GetProperty("commissionTotal").GetDecimal().Should().Be(10m);
        body.GetProperty("refundTotal").GetDecimal().Should().Be(5m);
        body.GetProperty("adjustmentTotal").GetDecimal().Should().Be(2m);
        body.GetProperty("netPayable").GetDecimal().Should().Be(87m, "gross 100 - commission 10 - refund 5 + adjustment 2");
        body.GetProperty("currency").GetString().Should().Be("EGP");
        body.GetProperty("approvedAt").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("paidAt").ValueKind.Should().Be(JsonValueKind.Null);

        await using (var db = _host.CreateContext())
        {
            var row = await db.Settlements.AsNoTracking().SingleAsync(s => s.Id == settlementId);
            row.CompanyId.Should().Be(companyId);
            row.PeriodStart.Should().Be(new DateOnly(2026, 12, 20));
            row.PeriodEnd.Should().Be(new DateOnly(2026, 12, 20));
            row.Status.Should().Be(SettlementStatus.Draft);
            row.GrossSales.Should().Be(100m);
            row.CommissionTotal.Should().Be(10m);
            row.RefundTotal.Should().Be(5m);
            row.AdjustmentTotal.Should().Be(2m);
            row.NetPayable.Should().Be(87m);
            row.SettlementNumber.Should().StartWith("ST-");
            row.ApprovedAt.Should().BeNull();
            row.PaidAt.Should().BeNull();
            (await db.Settlements.AsNoTracking().CountAsync(s => s.CompanyId == companyId)).Should().Be(1);
            (await db.FinancialTransactions.AsNoTracking().CountAsync(t => t.CompanyId == companyId))
                .Should().Be(4, "creating a settlement never rewrites the ledger");
        }

        // A second settlement for the same company and period is refused.
        var duplicate = await S11Http.SendAsync(admin.Client, HttpMethod.Post, "/api/v1/admin/settlements",
            new { companyId, periodFrom = "2026-12-20", periodTo = "2026-12-20" });
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(duplicate)).Should().Be(Errors.SettlementPeriodExists);

        // Invalid period and unknown company are refused; non-admin and anonymous callers are refused.
        (await S11Http.SendAsync(admin.Client, HttpMethod.Post, "/api/v1/admin/settlements",
            new { companyId, periodFrom = "2026-12-21", periodTo = "2026-12-20" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S11Http.SendAsync(admin.Client, HttpMethod.Post, "/api/v1/admin/settlements",
            new { companyId = Guid.NewGuid(), periodFrom = "2026-12-20", periodTo = "2026-12-20" })).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var customer = await _host.ActorAsync([RoleCodes.Customer]);
        (await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/admin/settlements",
            new { companyId, periodFrom = "2026-12-21", periodTo = "2026-12-21" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/admin/settlements",
            new { companyId, periodFrom = "2026-12-21", periodTo = "2026-12-21" })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        await using (var db = _host.CreateContext())
        {
            (await db.Settlements.AsNoTracking().CountAsync(s => s.CompanyId == companyId)).Should().Be(1);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Payment initiation
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Payment_initiation_creates_one_attempt_and_replays_the_same_key()
    {
        var shop = await SeedShopAsync(stock: 5);
        var (orderId, groupId, _, _) = await PlaceOrderAsync(shop.Customer, shop.OfferId, 1, "Cod");
        var other = await _host.ActorAsync([RoleCodes.Customer]);
        var body = new { orderId, paymentGroupId = (Guid?)null, method = "BankTransfer", expectedAmount = (decimal?)Price };

        // Another customer's order looks missing and writes nothing.
        var foreign = await S11Http.SendAsync(other.Client, HttpMethod.Post, "/api/v1/payments", body,
            idempotencyKey: "init-foreign-" + Guid.NewGuid().ToString("N"));
        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/payments", body, idempotencyKey: "anon-init"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Card is refused while no provider exists; the amount must match; an unknown method is 400.
        var cardKey = "init-card-" + Guid.NewGuid().ToString("N");
        var card = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/payments",
            new { orderId, paymentGroupId = (Guid?)null, method = "Card", expectedAmount = (decimal?)Price }, idempotencyKey: cardKey);
        card.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(card)).Should().Be(Errors.PaymentMethodUnavailable);

        var mismatchKey = "init-mismatch-" + Guid.NewGuid().ToString("N");
        var mismatch = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/payments",
            new { orderId, paymentGroupId = (Guid?)null, method = "BankTransfer", expectedAmount = (decimal?)24m }, idempotencyKey: mismatchKey);
        mismatch.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(mismatch)).Should().Be(Errors.PaymentAmountMismatch);

        var unknownMethod = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/payments",
            new { orderId, paymentGroupId = (Guid?)null, method = "Crypto", expectedAmount = (decimal?)Price }, idempotencyKey: "init-bad");
        unknownMethod.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        await using (var db = _host.CreateContext())
        {
            (await db.Payments.AsNoTracking().CountAsync(p => p.PaymentGroupId == groupId)).Should().Be(1, "only the checkout COD row exists");
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "payments.initiate")).Should().Be(0,
                "a refused initiation never leaves an idempotency record");
        }

        // A valid initiation stores one attempt linked to its idempotency record.
        var key = "init-key-" + Guid.NewGuid().ToString("N");
        var created = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/payments", body, idempotencyKey: key);
        var attempt = await JsonAsync(created, HttpStatusCode.Created, "initiate payment");
        var paymentId = attempt.GetProperty("paymentId").GetGuid();
        attempt.GetProperty("paymentGroupId").GetGuid().Should().Be(groupId);
        attempt.GetProperty("orderId").GetGuid().Should().Be(orderId);
        attempt.GetProperty("status").GetString().Should().Be("Pending");
        attempt.GetProperty("method").GetString().Should().Be("BankTransfer");
        attempt.GetProperty("amount").GetProperty("amount").GetDecimal().Should().Be(Price);
        attempt.GetProperty("amount").GetProperty("currency").GetString().Should().Be("EGP");
        attempt.GetProperty("instructions").GetString().Should().Be("TRANSFER_INSTRUCTIONS_PENDING");
        attempt.GetProperty("expiresAt").ValueKind.Should().Be(JsonValueKind.String);

        Guid recordId;
        await using (var db = _host.CreateContext())
        {
            var payments = await db.Payments.AsNoTracking().Where(p => p.PaymentGroupId == groupId).ToArrayAsync();
            payments.Should().HaveCount(2, "one checkout COD row and one bank-transfer attempt");
            var stored = payments.Single(p => p.Id == paymentId);
            stored.Method.Should().Be(PaymentMethod.BankTransfer);
            stored.Status.Should().Be(PaymentStatus.Pending);
            stored.Amount.Should().Be(Price);
            stored.Currency.Should().Be("EGP");
            stored.IdempotencyRecordId.Should().NotBeNull();

            var records = await db.IdempotencyRecords.AsNoTracking()
                .Where(r => r.Scope == "payments.initiate" && r.KeyHash == Sha256Hex(key)).ToArrayAsync();
            records.Should().ContainSingle("one record per key");
            records[0].Status.Should().Be(IdempotencyStatus.Completed);
            records[0].ResponseStatusCode.Should().Be(201);
            records[0].ResourceType.Should().Be(nameof(Payment));
            records[0].ResourceId.Should().Be(paymentId);
            records[0].ResponseBody.Should().Contain(paymentId.ToString());
            recordId = records[0].Id;
            stored.IdempotencyRecordId.Should().Be(recordId, "the payment row points at the record that created it");
        }

        // Replay with the same key returns the identical stored result and writes nothing.
        var replay = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/payments", body, idempotencyKey: key);
        var replayed = await JsonAsync(replay, HttpStatusCode.Created, "replay initiation");
        replayed.GetProperty("paymentId").GetGuid().Should().Be(paymentId);
        replayed.GetProperty("status").GetString().Should().Be(attempt.GetProperty("status").GetString());
        replayed.GetProperty("expiresAt").GetDateTimeOffset().Should().Be(attempt.GetProperty("expiresAt").GetDateTimeOffset());

        // Same key with a different payload is 409 and writes nothing.
        var reused = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/payments",
            new { orderId, paymentGroupId = (Guid?)null, method = "BankTransfer", expectedAmount = (decimal?)26m }, idempotencyKey: key);
        reused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(reused)).Should().Be(Errors.IdempotencyKeyReused);

        await using (var db = _host.CreateContext())
        {
            (await db.Payments.AsNoTracking().CountAsync(p => p.PaymentGroupId == groupId)).Should().Be(2);
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "payments.initiate")).Should().Be(1);
        }

        // Twenty concurrent identical requests with one fresh key create one payment and one record.
        var secondOrder = await PlaceOrderAsync(shop.Customer, shop.OfferId, 1, "Cod");
        var parallelKey = "init-par-" + Guid.NewGuid().ToString("N");
        var parallelBody = new { orderId = secondOrder.OrderId, paymentGroupId = (Guid?)null, method = "BankTransfer", expectedAmount = (decimal?)Price };
        var parallel = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ =>
            S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, "/api/v1/payments", parallelBody, idempotencyKey: parallelKey)));
        var parallelBodies = new List<JsonElement>();
        foreach (var response in parallel)
        {
            parallelBodies.Add(await JsonAsync(response, HttpStatusCode.Created, "parallel initiate"));
        }

        parallelBodies.Select(b => b.GetProperty("paymentId").GetGuid()).Distinct().Should().ContainSingle(
            "every concurrent caller receives the same stored attempt");

        await using (var db = _host.CreateContext())
        {
            (await db.Payments.AsNoTracking().CountAsync(p => p.PaymentGroupId == secondOrder.GroupId && p.Method == PaymentMethod.BankTransfer))
                .Should().Be(1, "one attempt only");
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "payments.initiate" && r.KeyHash == Sha256Hex(parallelKey)))
                .Should().Be(1);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Payment retry
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Payment_retry_creates_one_new_attempt_and_refuses_a_pending_one()
    {
        var shop = await SeedShopAsync(stock: 5);
        var (orderId, groupId, paymentId, _) = await PlaceOrderAsync(shop.Customer, shop.OfferId, 1, "BankTransfer");
        var other = await _host.ActorAsync([RoleCodes.Customer]);

        // A pending attempt is not retryable; another customer's attempt looks missing.
        var pending = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/payments/{paymentId}/retry",
            new { method = (string?)null }, idempotencyKey: "retry-pending-" + Guid.NewGuid().ToString("N"));
        pending.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(pending)).Should().Be(Errors.IllegalStateTransition);

        var foreign = await S11Http.SendAsync(other.Client, HttpMethod.Post, $"/api/v1/payments/{paymentId}/retry",
            new { method = (string?)null }, idempotencyKey: "retry-foreign-" + Guid.NewGuid().ToString("N"));
        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, $"/api/v1/payments/{paymentId}/retry",
            new { method = (string?)null }, idempotencyKey: "retry-anon")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        await using (var db = _host.CreateContext())
        {
            (await db.Payments.AsNoTracking().CountAsync(p => p.PaymentGroupId == groupId)).Should().Be(1, "no retry was created");
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "payments.retry")).Should().Be(0);
        }

        // A failed attempt is retryable.
        await using (var db = _host.CreateContext())
        {
            var payment = await db.Payments.SingleAsync(p => p.Id == paymentId);
            payment.MarkFailed("TEST_FAILURE", Now);
            await db.SaveChangesAsync();
        }

        // An unknown or numeric method string is a 400 validation error, never a 500, and writes nothing.
        var bogus = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/payments/{paymentId}/retry",
            new { method = "Bogus" }, idempotencyKey: "retry-bogus-" + Guid.NewGuid().ToString("N"));
        bogus.StatusCode.Should().Be(HttpStatusCode.BadRequest, await bogus.Content.ReadAsStringAsync());

        var numeric = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/payments/{paymentId}/retry",
            new { method = "3" }, idempotencyKey: "retry-numeric-" + Guid.NewGuid().ToString("N"));
        numeric.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        await using (var db = _host.CreateContext())
        {
            (await db.Payments.AsNoTracking().CountAsync(p => p.PaymentGroupId == groupId)).Should().Be(1);
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "payments.retry")).Should().Be(0);
        }

        var key = "retry-key-" + Guid.NewGuid().ToString("N");
        var retry = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/payments/{paymentId}/retry",
            new { method = (string?)null }, idempotencyKey: key);
        var attempt = await JsonAsync(retry, HttpStatusCode.Created, "retry payment");
        var newPaymentId = attempt.GetProperty("paymentId").GetGuid();
        newPaymentId.Should().NotBe(paymentId);
        attempt.GetProperty("paymentGroupId").GetGuid().Should().Be(groupId);
        attempt.GetProperty("orderId").GetGuid().Should().Be(orderId);
        attempt.GetProperty("status").GetString().Should().Be("Pending");
        attempt.GetProperty("method").GetString().Should().Be("BankTransfer", "the retry keeps the original method");
        attempt.GetProperty("amount").GetProperty("amount").GetDecimal().Should().Be(Price);

        await using (var db = _host.CreateContext())
        {
            var rows = await db.Payments.AsNoTracking().Where(p => p.PaymentGroupId == groupId).ToArrayAsync();
            rows.Should().HaveCount(2);
            var original = rows.Single(p => p.Id == paymentId);
            original.Status.Should().Be(PaymentStatus.Failed, "the failed attempt keeps its row");
            original.FailedReason.Should().Be("TEST_FAILURE");

            var created = rows.Single(p => p.Id == newPaymentId);
            created.Method.Should().Be(PaymentMethod.BankTransfer);
            created.Status.Should().Be(PaymentStatus.Pending);
            created.Amount.Should().Be(Price);
            created.Currency.Should().Be("EGP");
            created.IdempotencyRecordId.Should().NotBeNull();

            var records = await db.IdempotencyRecords.AsNoTracking()
                .Where(r => r.Scope == "payments.retry" && r.KeyHash == Sha256Hex(key)).ToArrayAsync();
            records.Should().ContainSingle();
            records[0].Status.Should().Be(IdempotencyStatus.Completed);
            records[0].ResponseStatusCode.Should().Be(201);
            records[0].ResourceType.Should().Be(nameof(Payment));
            records[0].ResourceId.Should().Be(newPaymentId);
            records[0].ResponseBody.Should().Contain(newPaymentId.ToString());
            created.IdempotencyRecordId.Should().Be(records[0].Id);
        }

        // Replay is identical; the same key with another payload is refused; nothing is written twice.
        var replay = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/payments/{paymentId}/retry",
            new { method = (string?)null }, idempotencyKey: key);
        (await JsonAsync(replay, HttpStatusCode.Created, "replay retry")).GetProperty("paymentId").GetGuid().Should().Be(newPaymentId);

        var reused = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/payments/{paymentId}/retry",
            new { method = "Cod" }, idempotencyKey: key);
        reused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(reused)).Should().Be(Errors.IdempotencyKeyReused);

        await using (var db = _host.CreateContext())
        {
            (await db.Payments.AsNoTracking().CountAsync(p => p.PaymentGroupId == groupId)).Should().Be(2);
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "payments.retry")).Should().Be(1);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Transfer proof
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Transfer_proof_is_stored_with_its_audit_row_and_refusals_write_nothing()
    {
        var shop = await SeedShopAsync(stock: 5);
        var (_, groupId, paymentId, _) = await PlaceOrderAsync(shop.Customer, shop.OfferId, 1, "BankTransfer");
        var other = await _host.ActorAsync([RoleCodes.Customer]);

        var validBody = new
        {
            fileAssetId = (Guid?)null,
            transferReference = "  BANK-REF-123  ",
            transferDate = "2026-12-20",
            declaredAmount = Price,
            senderBankName = "CIB",
        };

        // Another customer cannot submit a proof; the amount must match; anonymous is 401.
        (await S11Http.SendAsync(other.Client, HttpMethod.Post, $"/api/v1/payments/{paymentId}/transfer-proof", validBody,
            idempotencyKey: "proof-foreign-" + Guid.NewGuid().ToString("N"))).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var mismatchKey = "proof-mismatch-" + Guid.NewGuid().ToString("N");
        var mismatch = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/payments/{paymentId}/transfer-proof",
            new { fileAssetId = (Guid?)null, transferReference = "REF-X", transferDate = "2026-12-20", declaredAmount = 24m, senderBankName = "CIB" },
            idempotencyKey: mismatchKey);
        mismatch.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(mismatch)).Should().Be(Errors.PaymentAmountMismatch);

        (await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, $"/api/v1/payments/{paymentId}/transfer-proof", validBody,
            idempotencyKey: "proof-anon")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        await using (var db = _host.CreateContext())
        {
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == paymentId);
            payment.TransferReference.Should().BeNull("a refused proof writes nothing");
            payment.Status.Should().Be(PaymentStatus.Pending);
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TransferProofSubmitted" && a.EntityId == paymentId.ToString()))
                .Should().Be(0);
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "payments.transfer-proof" && r.KeyHash == Sha256Hex(mismatchKey)))
                .Should().Be(0, "a refused proof leaves no idempotency record");
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.ResourceId == paymentId)).Should().Be(0);
        }

        // A valid proof stores the reference, date, amount, bank and timestamp; the audit row is written.
        var key = "proof-key-" + Guid.NewGuid().ToString("N");
        var submitted = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/payments/{paymentId}/transfer-proof",
            validBody, idempotencyKey: key);
        var body = await JsonAsync(submitted, HttpStatusCode.Accepted, "submit transfer proof");
        body.GetProperty("paymentId").GetGuid().Should().Be(paymentId);
        body.GetProperty("status").GetString().Should().Be("Pending", "a proof never captures the payment by itself");
        body.GetProperty("transferReference").GetString().Should().Be("BANK-REF-123");
        body.GetProperty("transferDate").GetString().Should().Be("2026-12-20");
        body.GetProperty("declaredAmount").GetProperty("amount").GetDecimal().Should().Be(Price);
        body.GetProperty("declaredAmount").GetProperty("currency").GetString().Should().Be("EGP");
        body.GetProperty("senderBankName").GetString().Should().Be("CIB");
        body.GetProperty("proofFileId").ValueKind.Should().Be(JsonValueKind.Null);
        var submittedAt = body.GetProperty("submittedAt").GetDateTimeOffset();

        await using (var db = _host.CreateContext())
        {
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == paymentId);
            payment.Status.Should().Be(PaymentStatus.Pending);
            payment.TransferReference.Should().Be("BANK-REF-123", "the stored reference equals the response");
            payment.TransferDate.Should().Be(new DateOnly(2026, 12, 20));
            payment.TransferDeclaredAmount.Should().Be(Price);
            payment.TransferSenderBank.Should().Be("CIB");
            payment.ProofFileId.Should().BeNull();
            payment.TransferSubmittedAt.Should().NotBeNull();
            Math.Abs((payment.TransferSubmittedAt!.Value - submittedAt).TotalMilliseconds).Should().BeLessThan(1,
                "the response timestamp is the stored row");

            var audits = await db.AuditLogs.AsNoTracking()
                .Where(a => a.Action == "TransferProofSubmitted" && a.EntityId == paymentId.ToString()).ToArrayAsync();
            audits.Should().ContainSingle();
            audits[0].ActorUserId.Should().Be(shop.Customer.UserId);

            var records = await db.IdempotencyRecords.AsNoTracking()
                .Where(r => r.Scope == "payments.transfer-proof" && r.KeyHash == Sha256Hex(key)).ToArrayAsync();
            records.Should().ContainSingle();
            records[0].Status.Should().Be(IdempotencyStatus.Completed);
            records[0].ResponseStatusCode.Should().Be(202);
            records[0].ResourceType.Should().Be(nameof(Payment));
            records[0].ResourceId.Should().Be(paymentId);
            records[0].ResponseBody.Should().Contain("BANK-REF-123");
        }

        // Replay with the same key returns the identical stored result, no second audit row.
        var replay = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/payments/{paymentId}/transfer-proof",
            validBody, idempotencyKey: key);
        var replayed = await JsonAsync(replay, HttpStatusCode.Accepted, "replay proof");
        replayed.GetProperty("submittedAt").GetDateTimeOffset().Should().Be(submittedAt);

        // Same key with a different payload is 409 and writes nothing.
        var reused = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/payments/{paymentId}/transfer-proof",
            new { fileAssetId = (Guid?)null, transferReference = "OTHER-REF", transferDate = "2026-12-20", declaredAmount = Price, senderBankName = "CIB" },
            idempotencyKey: key);
        reused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(reused)).Should().Be(Errors.IdempotencyKeyReused);

        await using (var db = _host.CreateContext())
        {
            (await db.Payments.AsNoTracking().SingleAsync(p => p.Id == paymentId)).TransferReference.Should().Be("BANK-REF-123");
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TransferProofSubmitted" && a.EntityId == paymentId.ToString()))
                .Should().Be(1);
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "payments.transfer-proof" && r.ResourceId == paymentId))
                .Should().Be(1, "replay and key reuse write no second record for this payment");
        }

        // A proof on a COD payment is refused and writes nothing.
        var codOrder = await PlaceOrderAsync(shop.Customer, shop.OfferId, 1, "Cod");
        var codProof = await S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/payments/{codOrder.PaymentId}/transfer-proof",
            new { fileAssetId = (Guid?)null, transferReference = "COD-REF", transferDate = "2026-12-20", declaredAmount = Price, senderBankName = "CIB" },
            idempotencyKey: "proof-cod-" + Guid.NewGuid().ToString("N"));
        codProof.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(codProof)).Should().Be(Errors.IllegalStateTransition);

        await using (var db = _host.CreateContext())
        {
            (await db.Payments.AsNoTracking().SingleAsync(p => p.Id == codOrder.PaymentId)).TransferReference.Should().BeNull();
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TransferProofSubmitted" && a.EntityId == codOrder.PaymentId.ToString()))
                .Should().Be(0);
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "payments.transfer-proof" && r.ResourceId == codOrder.PaymentId))
                .Should().Be(0);
        }

        // Twenty concurrent identical requests with one fresh key: all 202, one audit row, one record.
        var parallelOrder = await PlaceOrderAsync(shop.Customer, shop.OfferId, 1, "BankTransfer");
        var parallelKey = "proof-par-" + Guid.NewGuid().ToString("N");
        var parallelBody = new
        {
            fileAssetId = (Guid?)null,
            transferReference = "PAR-REF",
            transferDate = "2026-12-20",
            declaredAmount = Price,
            senderBankName = "CIB",
        };
        var parallel = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ =>
            S11Http.SendAsync(shop.Customer.Client, HttpMethod.Post, $"/api/v1/payments/{parallelOrder.PaymentId}/transfer-proof",
                parallelBody, idempotencyKey: parallelKey)));
        var parallelBodies = new List<JsonElement>();
        foreach (var response in parallel)
        {
            parallelBodies.Add(await JsonAsync(response, HttpStatusCode.Accepted, "parallel proof"));
        }

        parallelBodies.Select(b => b.GetProperty("submittedAt").GetDateTimeOffset()).Distinct().Should().ContainSingle(
            "every concurrent caller gets the identical stored proof");

        await using (var db = _host.CreateContext())
        {
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TransferProofSubmitted" && a.EntityId == parallelOrder.PaymentId.ToString()))
                .Should().Be(1, "one audit row only");
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "payments.transfer-proof" && r.KeyHash == Sha256Hex(parallelKey)))
                .Should().Be(1);
            (await db.Payments.AsNoTracking().SingleAsync(p => p.Id == parallelOrder.PaymentId)).TransferReference.Should().Be("PAR-REF");
        }

        _ = groupId;
    }

    // ---------------------------------------------------------------------------------------------
    // Payment webhook
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Payment_webhook_rejects_tampered_stale_or_unknown_requests_and_writes_nothing()
    {
        var shop = await SeedShopAsync(stock: 5);
        var (orderId, groupId, paymentId, vendorOrderId) = await PlaceOrderAsync(shop.Customer, shop.OfferId, 1, "BankTransfer");
        var now = DateTimeOffset.UtcNow;
        var timestamp = now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var body = WebhookBody("evt-bad-" + Guid.NewGuid().ToString("N"), "payment.captured", paymentId, Price, "REF-1");

        // Missing signature, wrong signature, unknown provider and malformed signature all answer 401.
        (await SendWebhookAsync("test", body, null, null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var wrongSignature = await SendWebhookAsync("test", body, new string('0', 64), timestamp);
        wrongSignature.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await S11Http.CodeOf(wrongSignature)).Should().Be(Errors.WebhookSignatureInvalid);

        (await SendSignedWebhookAsync("evil", body, now)).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "a provider that is not configured looks exactly like a bad signature");
        (await SendWebhookAsync("test", body, "zz", timestamp)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Tampered body: a signature made for another body is refused.
        var tampered = body.Replace("\"amount\":25", "\"amount\":26");
        tampered.Should().NotBe(body);
        (await SendWebhookAsync("test", tampered, Sign(timestamp, body), timestamp)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Stale timestamp: correctly signed but outside the tolerance window.
        (await SendSignedWebhookAsync("test", body, now.AddHours(-1))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Invalid JSON and a missing event id are 400 with a valid signature.
        var badJson = "{not json";
        (await SendSignedWebhookAsync("test", badJson, now)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var noEventId = JsonSerializer.Serialize(new { type = "payment.captured", paymentId, amount = Price, currency = "EGP" });
        (await SendSignedWebhookAsync("test", noEventId, now)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // An unknown event type is acknowledged and changes nothing; an amount mismatch is 409 and rolls back.
        var unknownEventId = "evt-unknown-" + Guid.NewGuid().ToString("N");
        var unknownType = WebhookBody(unknownEventId, "payment.unknown", paymentId, Price);
        var acknowledged = await SendSignedWebhookAsync("test", unknownType, now);
        acknowledged.StatusCode.Should().Be(HttpStatusCode.OK);
        (await JsonAsync(acknowledged, HttpStatusCode.OK, "unknown webhook event")).GetProperty("received").GetBoolean().Should().BeTrue();

        var mismatchEventId = "evt-mismatch-" + Guid.NewGuid().ToString("N");
        var mismatch = WebhookBody(mismatchEventId, "payment.captured", paymentId, 24m, "REF-1");
        var mismatchResponse = await SendSignedWebhookAsync("test", mismatch, now);
        mismatchResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(mismatchResponse)).Should().Be(Errors.PaymentAmountMismatch);

        await using (var db = _host.CreateContext())
        {
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == paymentId);
            payment.Status.Should().Be(PaymentStatus.Pending, "no refused or tampered webhook captures the payment");
            payment.PaidAt.Should().BeNull();
            payment.Provider.Should().BeNull();
            payment.ProviderReference.Should().BeNull();
            payment.ProviderEventId.Should().BeNull();

            (await db.PaymentGroups.AsNoTracking().SingleAsync(g => g.Id == groupId)).Status.Should().Be(PaymentGroupStatus.Pending);
            (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId)).Status.Should().Be(OrderStatus.PendingPayment);
            (await db.VendorOrders.AsNoTracking().SingleAsync(v => v.Id == vendorOrderId)).Status.Should().Be(VendorOrderStatus.PendingPayment);
            (await db.FinancialTransactions.AsNoTracking().CountAsync(t => t.OrderId == orderId)).Should().Be(0, "no ledger row is written");
            (await db.Invoices.AsNoTracking().CountAsync(i => i.OrderId == orderId)).Should().Be(0, "no invoice is written");
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "webhook.test" && r.KeyHash == Sha256Hex(mismatchEventId)))
                .Should().Be(0, "a rolled back capture leaves no record");
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "webhook.test" && r.KeyHash == Sha256Hex(unknownEventId)))
                .Should().Be(0, "an unknown event type leaves no record");
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.ResourceId == paymentId))
                .Should().Be(0, "no accepted event points at this payment");
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.EntityId == paymentId.ToString())).Should().Be(0);
            var inventory = await db.Inventories.AsNoTracking().SingleAsync(i => i.Id == shop.InventoryId);
            inventory.QuantityOnHand.Should().Be(4);
            inventory.QuantityReserved.Should().Be(0);
        }
    }

    [Fact]
    public async Task Payment_webhook_capture_applies_once_and_stores_provider_ledger_and_invoice()
    {
        var shop = await SeedShopAsync(stock: 10);
        var customer = shop.Customer;

        // One valid capture: the payment, order, vendor order, ledger and invoice all move together.
        var first = await PlaceOrderAsync(customer, shop.OfferId, 1, "BankTransfer");
        var eventId = "evt-cap-" + Guid.NewGuid().ToString("N");
        var body = WebhookBody(eventId, "payment.captured", first.PaymentId, Price, "PROV-REF-1");
        var response = await SendSignedWebhookAsync("test", body, DateTimeOffset.UtcNow);
        (await JsonAsync(response, HttpStatusCode.OK, "valid capture webhook")).GetProperty("received").GetBoolean().Should().BeTrue();

        await using (var db = _host.CreateContext())
        {
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == first.PaymentId);
            payment.Status.Should().Be(PaymentStatus.Paid);
            payment.PaidAt.Should().NotBeNull();
            payment.Provider.Should().Be("test");
            payment.ProviderReference.Should().Be("PROV-REF-1");
            payment.ProviderEventId.Should().Be(eventId);
            payment.ReceivedById.Should().BeNull("a provider capture has no admin actor");
            payment.Amount.Should().Be(Price);

            (await db.PaymentGroups.AsNoTracking().SingleAsync(g => g.Id == first.GroupId)).Status.Should().Be(PaymentGroupStatus.Paid);
            (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == first.OrderId)).Status.Should().Be(OrderStatus.Paid);
            (await db.VendorOrders.AsNoTracking().SingleAsync(v => v.Id == first.VendorOrderId)).Status.Should().Be(VendorOrderStatus.Paid);

            var sales = await db.FinancialTransactions.AsNoTracking()
                .Where(t => t.PaymentId == first.PaymentId && t.Type == FinancialTransactionType.Sale).ToArrayAsync();
            sales.Should().ContainSingle("one Sale row per vendor order and payment");
            sales[0].OrderId.Should().Be(first.OrderId);
            sales[0].VendorOrderId.Should().Be(first.VendorOrderId);
            sales[0].CompanyId.Should().Be(shop.CompanyId);
            sales[0].Amount.Should().Be(Price);
            sales[0].Currency.Should().Be("EGP");

            var invoices = await db.Invoices.AsNoTracking().Where(i => i.OrderId == first.OrderId).ToArrayAsync();
            invoices.Should().ContainSingle();
            invoices[0].Status.Should().Be(InvoiceStatus.Issued);
            invoices[0].Total.Should().Be(Price);
            invoices[0].Subtotal.Should().Be(Price);
            invoices[0].TaxTotal.Should().Be(0m);
            invoices[0].IssuedToUserId.Should().Be(customer.UserId);
            invoices[0].InvoiceNumber.Should().StartWith("INV-");

            var records = await db.IdempotencyRecords.AsNoTracking()
                .Where(r => r.Scope == "webhook.test" && r.KeyHash == Sha256Hex(eventId)).ToArrayAsync();
            records.Should().ContainSingle();
            records[0].Status.Should().Be(IdempotencyStatus.Completed);
            records[0].ResponseStatusCode.Should().Be(200);
            records[0].ResponseBody.Should().NotBeNull();
            JsonDocument.Parse(records[0].ResponseBody!).RootElement.GetProperty("received").GetBoolean()
                .Should().BeTrue("the stored result is the acknowledged webhook body");
            records[0].ResourceId.Should().Be(first.PaymentId);

            var inventory = await db.Inventories.AsNoTracking().SingleAsync(i => i.Id == shop.InventoryId);
            inventory.QuantityOnHand.Should().Be(9);
            inventory.QuantityReserved.Should().Be(0);
        }

        // Replay of the same verified event is acknowledged and applies once.
        var replay = await SendSignedWebhookAsync("test", body, DateTimeOffset.UtcNow);
        replay.StatusCode.Should().Be(HttpStatusCode.OK);

        await using (var db = _host.CreateContext())
        {
            (await db.FinancialTransactions.AsNoTracking().CountAsync(t => t.PaymentId == first.PaymentId && t.Type == FinancialTransactionType.Sale))
                .Should().Be(1, "a replayed event never writes a second Sale row");
            (await db.Invoices.AsNoTracking().CountAsync(i => i.OrderId == first.OrderId)).Should().Be(1);
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "webhook.test" && r.KeyHash == Sha256Hex(eventId)))
                .Should().Be(1);
            (await db.Payments.AsNoTracking().SingleAsync(p => p.Id == first.PaymentId)).Status.Should().Be(PaymentStatus.Paid);
        }

        // payment.failed marks the attempt failed, records an audit row and never captures.
        var second = await PlaceOrderAsync(customer, shop.OfferId, 1, "BankTransfer");
        var failedEvent = "evt-fail-" + Guid.NewGuid().ToString("N");
        var failedBody = WebhookBody(failedEvent, "payment.failed", second.PaymentId, Price, "PROV-REF-2");
        (await SendSignedWebhookAsync("test", failedBody, DateTimeOffset.UtcNow)).StatusCode.Should().Be(HttpStatusCode.OK);

        await using (var db = _host.CreateContext())
        {
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == second.PaymentId);
            payment.Status.Should().Be(PaymentStatus.Failed);
            payment.FailedReason.Should().Be("ProviderFailure");
            payment.PaidAt.Should().BeNull();
            (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == second.OrderId)).Status
                .Should().Be(OrderStatus.PendingPayment, "a failed payment never marks the order paid");
            (await db.FinancialTransactions.AsNoTracking().CountAsync(t => t.PaymentId == second.PaymentId && t.Type == FinancialTransactionType.Sale))
                .Should().Be(0);
            (await db.Invoices.AsNoTracking().CountAsync(i => i.OrderId == second.OrderId)).Should().Be(0);
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "PaymentFailedByWebhook" && a.EntityId == second.PaymentId.ToString()))
                .Should().Be(1);
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "webhook.test" && r.KeyHash == Sha256Hex(failedEvent)))
                .Should().Be(1);
        }

        // A capture that lands after the order was cancelled is recorded for reconciliation, never applied.
        var third = await PlaceOrderAsync(customer, shop.OfferId, 1, "BankTransfer");
        await using (var db = _host.CreateContext())
        {
            await db.Orders.Where(o => o.Id == third.OrderId)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Cancelled));
        }

        var lateEvent = "evt-late-" + Guid.NewGuid().ToString("N");
        var lateBody = WebhookBody(lateEvent, "payment.captured", third.PaymentId, Price, "PROV-REF-3");
        (await SendSignedWebhookAsync("test", lateBody, DateTimeOffset.UtcNow)).StatusCode.Should().Be(HttpStatusCode.OK);

        await using (var db = _host.CreateContext())
        {
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == third.PaymentId);
            payment.Status.Should().Be(PaymentStatus.Pending, "late money never flips the state by itself");
            var adjustments = await db.FinancialTransactions.AsNoTracking()
                .Where(t => t.PaymentId == third.PaymentId && t.Type == FinancialTransactionType.Adjustment).ToArrayAsync();
            adjustments.Should().ContainSingle();
            adjustments[0].Description.Should().Be("LateCaptureReconciliation");
            adjustments[0].Amount.Should().Be(Price);
            (await db.FinancialTransactions.AsNoTracking().CountAsync(t => t.PaymentId == third.PaymentId && t.Type == FinancialTransactionType.Sale))
                .Should().Be(0);
            (await db.Invoices.AsNoTracking().CountAsync(i => i.OrderId == third.OrderId)).Should().Be(0);
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "LateCaptureRecorded" && a.EntityId == third.PaymentId.ToString()))
                .Should().Be(1);
        }

        // Twenty concurrent identical events with one event id apply exactly once.
        var fourth = await PlaceOrderAsync(customer, shop.OfferId, 1, "BankTransfer");
        var parallelEvent = "evt-par-" + Guid.NewGuid().ToString("N");
        var parallelBody = WebhookBody(parallelEvent, "payment.captured", fourth.PaymentId, Price, "PROV-REF-4");
        var parallelTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var parallelSignature = Sign(parallelTimestamp, parallelBody);
        var parallel = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ =>
            SendWebhookAsync("test", parallelBody, parallelSignature, parallelTimestamp)));
        parallel.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK, "every concurrent delivery is acknowledged");

        await using (var db = _host.CreateContext())
        {
            (await db.Payments.AsNoTracking().SingleAsync(p => p.Id == fourth.PaymentId)).Status.Should().Be(PaymentStatus.Paid);
            (await db.FinancialTransactions.AsNoTracking().CountAsync(t => t.PaymentId == fourth.PaymentId && t.Type == FinancialTransactionType.Sale))
                .Should().Be(1, "one Sale row only");
            (await db.Invoices.AsNoTracking().CountAsync(i => i.OrderId == fourth.OrderId)).Should().Be(1);
            (await db.IdempotencyRecords.AsNoTracking().CountAsync(r => r.Scope == "webhook.test" && r.KeyHash == Sha256Hex(parallelEvent)))
                .Should().Be(1);
            var inventory = await db.Inventories.AsNoTracking().SingleAsync(i => i.Id == shop.InventoryId);
            inventory.QuantityOnHand.Should().Be(6, "only the first, second and fourth orders took the sold unit");
            inventory.QuantityReserved.Should().Be(0);
        }
    }
}
