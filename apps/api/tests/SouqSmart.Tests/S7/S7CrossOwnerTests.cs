using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Features.Orders;
using SouqSmart.Domain.Entities;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S7;

/// <summary>
/// INV-07 at the route layer: another customer's order and another company's vendor order are
/// indistinguishable from a missing row (404), never 403 with a hint that the row exists.
/// </summary>
public sealed class S7CrossOwnerTests : IClassFixture<S7TestHost>
{
    private readonly S7TestHost _host;

    public S7CrossOwnerTests(S7TestHost host) => _host = host;

    private static string Unique(string prefix) => $"{prefix}.{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Another_customer_cannot_read_track_or_cancel_an_order()
    {
        var (customerA, csrfA, order) = await PlaceOrderAsync();

        var (customerB, csrfB) = await _host.CustomerAsync(Unique("s7.owner.b"));

        (await customerB.GetAsync($"/api/v1/orders/{order.OrderId}"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await customerB.GetAsync($"/api/v1/orders/{order.OrderId}/tracking"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await S1TestHost.PostAsJsonAsync(
                customerB,
                $"/api/v1/orders/{order.OrderId}/cancel",
                new { reason = "ChangedMind" },
                csrfB))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        // The owner can still read it; the miss above was authorization, not a broken route.
        (await customerA.GetAsync($"/api/v1/orders/{order.OrderId}"))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await S4TestSupport.ReadAsync<OrderDetailDto>(
            await customerA.GetAsync($"/api/v1/orders/{order.OrderId}")))
            .Should().NotBeNull();

        _ = csrfA;
    }

    [Fact]
    public async Task Another_company_cannot_read_or_update_a_vendor_order()
    {
        var (_, _, order) = await PlaceOrderAsync();
        var (_, _, _, otherVendorCsrf) = await S4TestSupport.VendorAsync(_host, Unique("s7.owner.vendor"));
        var otherVendor = await VendorClientAsync(Unique("s7.owner.vendor2"));

        var vendorOrderId = order.VendorOrders.Single().Id;

        (await otherVendor.Client.GetAsync($"/api/v1/vendor/orders/{vendorOrderId}"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        var update = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/vendor/orders/{vendorOrderId}/status")
        {
            Content = JsonContent.Create(new { status = "Processing", reason = "cross-owner" }),
        };
        update.Headers.Add("X-CSRF-TOKEN", otherVendor.Csrf);

        (await otherVendor.Client.SendAsync(update)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        _ = otherVendorCsrf;
    }

    [Fact]
    public async Task Another_customer_cannot_see_the_order_in_a_list_and_only_the_buyer_reads_its_shipment()
    {
        var (customerA, _, order) = await PlaceOrderAsync();
        var (customerB, _) = await _host.CustomerAsync(Unique("s7.owner.list"));

        var otherList = await customerB.GetStringAsync("/api/v1/orders");
        otherList.Should().NotContain(order.OrderId.ToString(), "the list is owner-scoped");

        var otherVendor = await VendorClientAsync(Unique("s7.owner.list.vendor"));
        var otherVendorBody = await otherVendor.Client.GetStringAsync("/api/v1/vendor/orders");
        otherVendorBody.Should().NotContain(
            order.VendorOrders.Single().VendorOrderNumber,
            "the vendor list is scoped to the active company");

        var vendorOrder = _host.Orders.VendorOrders.Single(row => row.Id == order.VendorOrders.Single().Id);
        var shipment = Shipment.Create(
            $"SHP-{Guid.NewGuid():N}"[..14],
            vendorOrder.Id,
            vendorOrder.CompanyId,
            "Carrier",
            "TRACK-1",
            "{}",
            _host.Clock.UtcNow);
        _host.Orders.Shipments.Add(shipment);

        (await customerB.GetAsync($"/api/v1/shipments/{shipment.Id}/tracking"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await customerA.GetAsync($"/api/v1/shipments/{shipment.Id}/tracking"))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_paused_company_cannot_update_a_vendor_order_but_can_read_it()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, Unique("s7.paused.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 25m, 5, "Paused phone", $"PAUSE-{Guid.NewGuid():N}"[..18]);
        _host.SeedShippingRate();

        var (buyer, buyerCsrf) = await _host.CustomerAsync(Unique("s7.paused.buyer"));
        (await S1TestHost.PostAsJsonAsync(buyer, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, buyerCsrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var order = await ConfirmAsync(buyer, buyerCsrf);
        var vendorOrderId = order.VendorOrders.Single().Id;

        var storedCompany = _host.Companies.Companies.Single(candidate => candidate.Id == company.Id);
        storedCompany.SetSellingStatus(true, _host.Clock.UtcNow);
        storedCompany.Status.Should().Be(SouqSmart.Domain.Enums.CompanyStatus.Approved);
        storedCompany.SellingPaused.Should().BeTrue();

        var update = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/vendor/orders/{vendorOrderId}/status")
        {
            Content = JsonContent.Create(new { status = "Processing", reason = "paused" }),
        };
        update.Headers.Add("X-CSRF-TOKEN", csrf);

        var refused = await client.SendAsync(update);
        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S4TestSupport.ErrorOf(refused)).Code.Should().Be("SELLING_PAUSED");

        (await client.GetAsync($"/api/v1/vendor/orders/{vendorOrderId}")).StatusCode
            .Should().Be(HttpStatusCode.OK, "a paused company can still see its orders");
    }

    [Fact]
    public async Task A_non_approved_company_cannot_update_a_vendor_order()
    {
        var (client, csrf, _, _) = await S4TestSupport.VendorAsync(
            _host, Unique("s7.pending.vendor"), approved: false);

        var update = new HttpRequestMessage(
            HttpMethod.Patch,
            $"/api/v1/vendor/orders/{Guid.NewGuid()}/status")
        {
            Content = JsonContent.Create(new { status = "Processing", reason = "not approved" }),
        };
        update.Headers.Add("X-CSRF-TOKEN", csrf);

        var refused = await client.SendAsync(update);

        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S4TestSupport.ErrorOf(refused)).Code.Should().Be("COMPANY_NOT_ACTIVE");
    }

    private static async Task<CheckoutConfirmationDto> ConfirmAsync(HttpClient client, string csrf)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/checkout/confirm")
        {
            Content = JsonContent.Create(new { paymentMethod = "Cod", expectedGrandTotal = 25m }),
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf);
        request.Headers.Add("Idempotency-Key", $"paused-{Guid.NewGuid():N}");

        var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await S4TestSupport.ReadAsync<CheckoutConfirmationDto>(response);
    }

    private async Task<(HttpClient Client, string Csrf)> VendorClientAsync(string email)
    {
        var (client, csrf, _, _) = await S4TestSupport.VendorAsync(_host, email);
        return (client, csrf);
    }

    private async Task<(HttpClient Client, string Csrf, CheckoutConfirmationDto Order)> PlaceOrderAsync()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("s7.owner.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 25m, 5, "Owner phone", $"OWNER-{Guid.NewGuid():N}"[..18]);
        _host.SeedShippingRate();

        var (client, csrf) = await _host.CustomerAsync(Unique("s7.owner.a"));
        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/checkout/confirm")
        {
            Content = JsonContent.Create(new { paymentMethod = "Cod", expectedGrandTotal = 25m }),
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf);
        request.Headers.Add("Idempotency-Key", $"cross-owner-{Guid.NewGuid():N}");
        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var order = await S4TestSupport.ReadAsync<CheckoutConfirmationDto>(response);
        return (client, csrf, order);
    }
}
