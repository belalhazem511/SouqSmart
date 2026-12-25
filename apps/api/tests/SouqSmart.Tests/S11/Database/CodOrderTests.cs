using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// Cash on delivery, end to end through the real API on real PostgreSQL. COD is collected when the
/// last parcel is delivered (S8), so a vendor must be able to process, ship and deliver a COD order
/// while its payment is still Pending. Everything is read back with a fresh DbContext: the payment
/// (Paid, one capture), one Sale ledger row, one invoice, the stock, the parent order and a return
/// that can be opened afterwards.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class CodOrderTests(S11RealPostgresHost host)
{
    private readonly S11RealPostgresHost _host = host;
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    private sealed record CodSetup(TestActor Vendor, TestActor Customer, Guid CompanyId, Guid OfferId, Guid InventoryId, decimal Price);

    private async Task<CodSetup> SeedCodShopAsync(int stock = 5)
    {
        var (vendor, companyId) = await _host.CompanyAsync();
        var customer = await _host.ActorAsync([RoleCodes.Customer]);
        await using var db = _host.CreateContext();
        await db.Companies.Where(c => c.Id == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CompanyStatus.Approved));

        var tag = Guid.NewGuid().ToString("N");
        var category = Category.Create(null, $"cod-cat-{tag}"[..30], "تصنيف", "Category", null, null, null, 0, Now);
        db.Categories.Add(category);
        var product = Product.Create($"cod-prod-{tag}"[..40], "منتج", $"COD product {tag[..8]}", "وصف", "Short",
            "وصف كامل", "Full description", null, category.Id, companyId, Now);
        product.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now);
        db.Products.Add(product);
        var variant = ProductVariant.Create(product.Id, $"COD-{tag}"[..20], "افتراضي", "Default",
            null, null, null, null, null, null, true, Now);
        db.ProductVariants.Add(variant);
        await db.SaveChangesAsync();

        var offer = SellerOffer.Create(product.Id, variant.Id, companyId, 25m, null, 1, null, null, null, true, Now);
        db.SellerOffers.Add(offer);
        var inventory = Inventory.Create(offer.Id, companyId, variant.Id, stock, 1, Now);
        db.Inventories.Add(inventory);
        db.InventoryTransactions.Add(InventoryTransaction.ForHold(
            inventory.Id, offer.Id, InventoryTransactionType.StockIn, stock, stock, null, Now, "Opening stock"));
        await db.SaveChangesAsync();
        return new CodSetup(vendor, customer, companyId, offer.Id, inventory.Id, 25m);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode expected, string because)
    {
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, "{0}: {1}", because, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<(Guid OrderId, Guid VendorOrderId, Guid ItemId)> PlaceCodOrderAsync(CodSetup setup, int quantity = 1)
    {
        var added = await S11Http.SendAsync(setup.Customer.Client, HttpMethod.Post, "/api/v1/cart/items",
            new { offerId = setup.OfferId, quantity, replace = false });
        await JsonAsync(added, HttpStatusCode.OK, "cart add");

        var confirm = await S11Http.SendAsync(setup.Customer.Client, HttpMethod.Post, "/api/v1/checkout/confirm",
            new { paymentMethod = "Cod", expectedGrandTotal = 0m }, idempotencyKey: Guid.NewGuid().ToString("N"));
        var body = await JsonAsync(confirm, HttpStatusCode.OK, "checkout confirm (COD)");
        var orderId = body.GetProperty("orderId").GetGuid();
        var vendorOrderId = body.GetProperty("vendorOrders")[0].GetProperty("id").GetGuid();
        await using var db = _host.CreateContext();
        var itemId = await db.OrderItems.AsNoTracking().Where(i => i.OrderId == orderId).Select(i => i.Id).SingleAsync();
        return (orderId, vendorOrderId, itemId);
    }

    private async Task<HttpResponseMessage> MoveAsync(CodSetup setup, Guid vendorOrderId, string status) =>
        await S11Http.SendAsync(setup.Vendor.Client, HttpMethod.Patch, $"/api/v1/vendor/orders/{vendorOrderId}/status",
            new { status, reason = (string?)null });

    [Fact]
    public async Task Cod_order_is_processed_shipped_and_delivered_then_captured_once_and_can_be_returned()
    {
        var setup = await SeedCodShopAsync();
        var (orderId, vendorOrderId, itemId) = await PlaceCodOrderAsync(setup);

        var processing = await MoveAsync(setup, vendorOrderId, "Processing");
        await JsonAsync(processing, HttpStatusCode.OK, "a vendor must be able to start a COD order while payment is pending");
        await JsonAsync(await MoveAsync(setup, vendorOrderId, "Shipped"), HttpStatusCode.OK, "ship the COD order");
        await JsonAsync(await MoveAsync(setup, vendorOrderId, "Delivered"), HttpStatusCode.OK, "deliver the COD order");

        await using (var db = _host.CreateContext())
        {
            var group = await db.PaymentGroups.AsNoTracking().SingleAsync(g => g.OrderId == orderId);
            var payments = await db.Payments.AsNoTracking().Where(p => p.PaymentGroupId == group.Id).ToArrayAsync();
            payments.Should().ContainSingle("COD creates one payment row");
            payments[0].Method.Should().Be(PaymentMethod.Cod);
            payments[0].Status.Should().Be(PaymentStatus.Paid, "the vendor's delivery collects the COD payment in the same transaction");

            var sales = await db.FinancialTransactions.AsNoTracking()
                .Where(t => t.VendorOrderId == vendorOrderId && t.Type == FinancialTransactionType.Sale).ToArrayAsync();
            sales.Should().ContainSingle("one Sale ledger row per vendor order and payment");
            sales[0].PaymentId.Should().Be(payments[0].Id);

            var invoices = await db.Invoices.AsNoTracking().Where(i => i.OrderId == orderId).ToArrayAsync();
            invoices.Should().ContainSingle("one sale invoice for the order");

            var inventory = await db.Inventories.AsNoTracking().SingleAsync(i => i.Id == setup.InventoryId);
            inventory.QuantityOnHand.Should().Be(4, "one unit is sold");
            inventory.QuantityReserved.Should().Be(0, "the checkout hold became a sale, nothing stays reserved");

            (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId)).Status.Should().Be(OrderStatus.Delivered);
            (await db.VendorOrders.AsNoTracking().SingleAsync(v => v.Id == vendorOrderId)).Status.Should().Be(VendorOrderStatus.Delivered);
        }

        // A return can be opened for the delivered quantity after the COD order is delivered.
        var created = await S11Http.SendAsync(setup.Customer.Client, HttpMethod.Post, "/api/v1/returns", new
        {
            orderId,
            items = new[] { new { orderItemId = itemId, quantity = 1, reason = "Damaged", note = (string?)null, condition = (string?)null } },
            evidenceFileAssetIds = Array.Empty<Guid>(),
            preferredResolution = "Refund",
            pickupAddressId = (Guid?)null,
        });
        var returnBody = await JsonAsync(created, HttpStatusCode.Created, "return on a delivered COD order");
        var returnId = returnBody.GetProperty("summary").GetProperty("id").GetGuid();
        await using (var db = _host.CreateContext())
        {
            var stored = await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == returnId);
            stored.Status.Should().Be(ReturnRequestStatus.Requested);
            stored.OrderId.Should().Be(orderId);
        }
    }

    [Fact]
    public async Task Cod_order_cancelled_before_shipping_restores_stock_once_and_never_captures_payment()
    {
        var setup = await SeedCodShopAsync();
        var (orderId, _, _) = await PlaceCodOrderAsync(setup);

        await using (var db = _host.CreateContext())
        {
            (await db.Inventories.AsNoTracking().SingleAsync(i => i.Id == setup.InventoryId))
                .QuantityOnHand.Should().Be(4, "checkout claims the unit");
        }

        var cancel = await S11Http.SendAsync(setup.Customer.Client, HttpMethod.Post, $"/api/v1/orders/{orderId}/cancel",
            new { reason = "Changed my mind" });
        await JsonAsync(cancel, HttpStatusCode.OK, "customer cancels an unpaid COD order before shipping");

        await using (var db = _host.CreateContext())
        {
            var inventory = await db.Inventories.AsNoTracking().SingleAsync(i => i.Id == setup.InventoryId);
            inventory.QuantityOnHand.Should().Be(5, "the unit returns to sale");
            inventory.QuantityReserved.Should().Be(0);

            var returns = await db.InventoryTransactions.AsNoTracking()
                .Where(t => t.ReferenceId == orderId && t.Type == InventoryTransactionType.Return).ToArrayAsync();
            returns.Should().ContainSingle("the stock is restored exactly once");

            (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId)).Status.Should().Be(OrderStatus.Cancelled);

            var group = await db.PaymentGroups.AsNoTracking().SingleAsync(g => g.OrderId == orderId);
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.PaymentGroupId == group.Id);
            payment.Status.Should().Be(PaymentStatus.Pending, "an order that is never delivered never captures a COD payment");
            (await db.FinancialTransactions.AsNoTracking().CountAsync(t => t.OrderId == orderId
                && t.Type == FinancialTransactionType.Sale)).Should().Be(0);
            (await db.Invoices.AsNoTracking().CountAsync(i => i.OrderId == orderId)).Should().Be(0);
        }
    }

    [Fact]
    public async Task Cod_order_cannot_be_delivered_twice_and_captures_payment_exactly_once()
    {
        var setup = await SeedCodShopAsync();
        var (orderId, vendorOrderId, _) = await PlaceCodOrderAsync(setup);

        await JsonAsync(await MoveAsync(setup, vendorOrderId, "Processing"), HttpStatusCode.OK, "process the COD order");
        await JsonAsync(await MoveAsync(setup, vendorOrderId, "Shipped"), HttpStatusCode.OK, "ship the COD order");
        await JsonAsync(await MoveAsync(setup, vendorOrderId, "Delivered"), HttpStatusCode.OK, "deliver the COD order");

        Guid paymentId;
        DateTimeOffset paidAt;
        await using (var db = _host.CreateContext())
        {
            var group = await db.PaymentGroups.AsNoTracking().SingleAsync(g => g.OrderId == orderId);
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.PaymentGroupId == group.Id);
            payment.Status.Should().Be(PaymentStatus.Paid);
            paymentId = payment.Id;
            paidAt = payment.UpdatedAt ?? payment.CreatedAt;
        }

        foreach (var actor in new[] { setup.Vendor, setup.Customer })
        {
            var again = actor == setup.Vendor
                ? await MoveAsync(setup, vendorOrderId, "Delivered")
                : await S11Http.SendAsync(setup.Customer.Client, HttpMethod.Post, $"/api/v1/orders/{orderId}/cancel", new { reason = "too late" });
            ((int)again.StatusCode).Should().BeOneOf(new[] { 400, 409 },
                "the state machine refuses a second delivery and a cancel after delivery: " + await again.Content.ReadAsStringAsync());
        }

        await using (var db = _host.CreateContext())
        {
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == paymentId);
            payment.Status.Should().Be(PaymentStatus.Paid, "one capture only");
            (payment.UpdatedAt ?? payment.CreatedAt).Should().Be(paidAt, "the refused second delivery does not touch the captured payment");
            (await db.FinancialTransactions.AsNoTracking().CountAsync(t => t.OrderId == orderId && t.Type == FinancialTransactionType.Sale))
                .Should().Be(1, "one Sale ledger row only");
            (await db.Invoices.AsNoTracking().CountAsync(i => i.OrderId == orderId)).Should().Be(1, "one invoice only");
            var inventory = await db.Inventories.AsNoTracking().SingleAsync(i => i.Id == setup.InventoryId);
            inventory.QuantityOnHand.Should().Be(4, "stock is sold once");
            inventory.QuantityReserved.Should().Be(0);
            (await db.VendorOrders.AsNoTracking().SingleAsync(v => v.Id == vendorOrderId)).Status.Should().Be(VendorOrderStatus.Delivered);
            (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId)).Status.Should().Be(OrderStatus.Delivered);
        }
    }

    [Fact]
    public async Task Cod_order_cancel_is_refused_after_processing_and_there_is_no_delivery_failure_transition()
    {
        // The status machine (VendorOrderStatus) has no delivery-failed or refused state, so a
        // failed delivery cannot be expressed through the API; recorded as a gap in the handoff.
        Enum.GetNames<VendorOrderStatus>().Should().NotContain(name =>
            name.Contains("Fail", StringComparison.OrdinalIgnoreCase) || name.Contains("Refus", StringComparison.OrdinalIgnoreCase));

        var setup = await SeedCodShopAsync();
        var (orderId, vendorOrderId, _) = await PlaceCodOrderAsync(setup);
        await JsonAsync(await MoveAsync(setup, vendorOrderId, "Processing"), HttpStatusCode.OK, "process the COD order");

        var cancel = await S11Http.SendAsync(setup.Customer.Client, HttpMethod.Post, $"/api/v1/orders/{orderId}/cancel",
            new { reason = "Changed my mind" });
        ((int)cancel.StatusCode).Should().BeOneOf(new[] { 400, 409 }, await cancel.Content.ReadAsStringAsync());

        var failed = await MoveAsync(setup, vendorOrderId, "DeliveryFailed");
        failed.StatusCode.Should().Be(HttpStatusCode.BadRequest, await failed.Content.ReadAsStringAsync());

        await using (var db = _host.CreateContext())
        {
            (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId)).Status.Should().NotBe(OrderStatus.Cancelled,
                "a processed COD order is not cancelled by the customer");
            (await db.VendorOrders.AsNoTracking().SingleAsync(v => v.Id == vendorOrderId)).Status.Should().Be(VendorOrderStatus.Processing);
            var inventory = await db.Inventories.AsNoTracking().SingleAsync(i => i.Id == setup.InventoryId);
            inventory.QuantityOnHand.Should().Be(4, "the unit is still sold to the order, a refused cancel does not return it");
            inventory.QuantityReserved.Should().Be(0);
            (await db.InventoryTransactions.AsNoTracking().CountAsync(t => t.ReferenceId == orderId
                && t.Type == InventoryTransactionType.Return)).Should().Be(0, "no stock is returned by a refused cancel");

            var group = await db.PaymentGroups.AsNoTracking().SingleAsync(g => g.OrderId == orderId);
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.PaymentGroupId == group.Id);
            payment.Status.Should().Be(PaymentStatus.Pending, "no capture without delivery");
            (await db.FinancialTransactions.AsNoTracking().CountAsync(t => t.OrderId == orderId
                && t.Type == FinancialTransactionType.Sale)).Should().Be(0, "no Sale ledger row");
            (await db.Invoices.AsNoTracking().CountAsync(i => i.OrderId == orderId)).Should().Be(0, "no invoice");
        }
    }
}
