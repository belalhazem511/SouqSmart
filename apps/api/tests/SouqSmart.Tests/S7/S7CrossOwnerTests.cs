using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Features.Orders;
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
