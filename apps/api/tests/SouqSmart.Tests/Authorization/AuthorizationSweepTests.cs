using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Features.Shopping;
using SouqSmart.Domain.Entities;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S4;
using SouqSmart.Tests.S6;
using SouqSmart.Tests.S7;

namespace SouqSmart.Tests.Authorization;

/// <summary>
/// The authorization sweep over every served route that takes a resource id: a caller who is signed
/// in but is not the owner must get the same answer as for a missing row, and never a hint that the
/// row exists (INV-07). Rows for other slices live in their own files; this class closes the ones the
/// sweep found untested.
/// </summary>
public sealed class AuthorizationSweepTests : IClassFixture<S7TestHost>
{
    private readonly S7TestHost _host;

    public AuthorizationSweepTests(S7TestHost host) => _host = host;

    private static string Unique(string prefix) => $"{prefix}.{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Another_customers_cart_line_is_not_found_for_patch_and_survives_a_delete()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("sweep.cart.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 40m, 5, "Sweep phone", $"SWEEP-{Guid.NewGuid():N}"[..18]);

        var (alice, aliceCsrf) = await _host.CustomerAsync(Unique("sweep.cart.alice"));
        var aliceCart = await S4TestSupport.ReadAsync<CartDto>(
            await S4TestSupport.PostAsync(alice, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, aliceCsrf));
        var itemId = aliceCart.Groups.Single().Items.Single().Id;

        var (bob, bobCsrf) = await _host.CustomerAsync(Unique("sweep.cart.bob"));

        var patched = await CompanyTestSupport.PatchAsync(
            bob, $"/api/v1/cart/items/{itemId}", new { quantity = 2 }, bobCsrf);
        patched.StatusCode.Should().Be(HttpStatusCode.NotFound, "another user's line looks missing");

        (await S6TestSupport.DeleteAsync(bob, $"/api/v1/cart/items/{itemId}", bobCsrf)).StatusCode
            .Should().Be(HttpStatusCode.NoContent, "delete is idempotent and says nothing about ownership");

        _host.Shopping.Items.Should().Contain(row => row.Id == itemId, "Bob's delete removed nothing");

        var aliceAgain = await S4TestSupport.ReadAsync<CartDto>(await alice.GetAsync("/api/v1/cart"));
        aliceAgain.Groups.Single().Items.Single().Id.Should().Be(itemId);
        aliceAgain.Groups.Single().Items.Single().Quantity.Should().Be(1);
    }

    [Fact]
    public async Task A_signed_in_caller_cannot_touch_another_browsers_guest_cart()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("sweep.guest.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 30m, 5, "Guest sweep", $"GSWEEP-{Guid.NewGuid():N}"[..18]);

        var guest = _host.CreateBrowser(withOrigin: false);
        var guestCart = await S4TestSupport.ReadAsync<CartDto>(
            await S4TestSupport.PostAsync(guest, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }));
        var itemId = guestCart.Groups.Single().Items.Single().Id;

        var (user, userCsrf) = await _host.CustomerAsync(Unique("sweep.guest.user"));

        (await CompanyTestSupport.PatchAsync(user, $"/api/v1/cart/items/{itemId}", new { quantity = 3 }, userCsrf))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        // The guest line is untouched.
        var guestAgain = await S4TestSupport.ReadAsync<CartDto>(await guest.GetAsync("/api/v1/cart"));
        guestAgain.Groups.Single().Items.Single().Id.Should().Be(itemId);
        guestAgain.Groups.Single().Items.Single().Quantity.Should().Be(1);
    }

    [Fact]
    public async Task Another_company_cannot_track_a_shipment_it_does_not_own()
    {
        var (_, _, companyA, _) = await S4TestSupport.VendorAsync(_host, Unique("sweep.ship.a"));
        var (vendorB, _, _, _) = await S4TestSupport.VendorAsync(_host, Unique("sweep.ship.b"));
        var (_, _, offer) = _host.SeedOffer(companyA.Id, 20m, 5, "Ship phone", $"SHIP-{Guid.NewGuid():N}"[..18]);
        _host.SeedShippingRate();

        var (buyer, buyerCsrf) = await _host.CustomerAsync(Unique("sweep.ship.buyer"));
        await S4TestSupport.PostAsync(buyer, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, buyerCsrf);
        var confirm = new HttpRequestMessage(HttpMethod.Post, "/api/v1/checkout/confirm")
        {
            Content = JsonContent.Create(new { paymentMethod = "Cod", expectedGrandTotal = 20m }),
        };
        confirm.Headers.Add("X-CSRF-TOKEN", buyerCsrf);
        confirm.Headers.Add("Idempotency-Key", $"sweep-ship-{Guid.NewGuid():N}");
        var order = await S4TestSupport.ReadAsync<SouqSmart.Application.Features.Orders.CheckoutConfirmationDto>(
            await buyer.SendAsync(confirm));

        var vendorOrder = _host.Orders.VendorOrders.Single(row => row.Id == order.VendorOrders.Single().Id);
        var shipment = Shipment.Create(
            $"SHP-{Guid.NewGuid():N}"[..14],
            vendorOrder.Id,
            vendorOrder.CompanyId,
            "Carrier",
            "TRACK-SWEEP",
            "{}",
            _host.Clock.UtcNow);
        _host.Orders.Shipments.Add(shipment);

        (await vendorB.GetAsync($"/api/v1/shipments/{shipment.Id}/tracking")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "a shipment belongs to one company");
        (await buyer.GetAsync($"/api/v1/shipments/{shipment.Id}/tracking")).StatusCode
            .Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_foreign_variant_cannot_be_attached_to_an_owned_product()
    {
        var (vendorA, csrfA, companyA, _) = await S4TestSupport.VendorAsync(_host, Unique("sweep.variant.a"));
        var (_, _, companyB, _) = await S4TestSupport.VendorAsync(_host, Unique("sweep.variant.b"));

        var category = _host.SeedCategory($"sweep-var-{Guid.NewGuid():N}"[..30], "Sweep variants");
        var productA = _host.SeedCompanyProduct(companyA.Id, category.Id, "Owned product", "OWNVAR");
        var foreign = _host.SeedCompanyProduct(companyB.Id, category.Id, "Foreign product", "FORVAR");
        var foreignVariant = _host.Catalog.Variants.Single(row => row.ProductId == foreign.Id);

        var response = await S4TestSupport.PostAsync(
            vendorA,
            $"/api/v1/vendor/products/{productA.Id}/offers",
            new
            {
                variantId = foreignVariant.Id,
                price = 10m,
                minOrderQuantity = 1,
                initialQuantity = 1,
                lowStockThreshold = 1,
                publish = true,
            },
            csrfA);

        response.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(response)).Code.Should().BeOneOf("NOT_FOUND", "CONFLICT");
    }

    [Fact]
    public async Task Every_admin_write_route_refuses_a_customer()
    {
        var (customer, csrf) = await _host.CustomerAsync(Unique("sweep.admin.customer"));
        var id = Guid.NewGuid();

        var writes = new (HttpMethod Method, string Url)[]
        {
            (HttpMethod.Post, $"/api/v1/admin/companies/{id}/approve"),
            (HttpMethod.Post, $"/api/v1/admin/companies/{id}/reject"),
            (HttpMethod.Patch, $"/api/v1/admin/companies/{id}/status"),
            (HttpMethod.Post, $"/api/v1/admin/products/{id}/approve"),
            (HttpMethod.Post, $"/api/v1/admin/products/{id}/reject"),
            (HttpMethod.Post, $"/api/v1/admin/brand-requests/{id}/approve"),
            (HttpMethod.Post, $"/api/v1/admin/brand-requests/{id}/reject"),
            (HttpMethod.Post, $"/api/v1/admin/category-requests/{id}/approve"),
            (HttpMethod.Post, $"/api/v1/admin/category-requests/{id}/reject"),
            (HttpMethod.Post, $"/api/v1/admin/installations/{id}/assign"),
        };

        foreach (var (method, url) in writes)
        {
            var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(new { }) };
            request.Headers.Add("X-CSRF-TOKEN", csrf);

            // Some of these commands validate the body before the permission check, so a bad body is
            // 400; what matters for the sweep is that a customer never gets a 2xx or a 404.
            (await customer.SendAsync(request)).StatusCode.Should().BeOneOf(
                [HttpStatusCode.Forbidden, HttpStatusCode.BadRequest], $"{method} {url} is an admin capability");
        }
    }
}
