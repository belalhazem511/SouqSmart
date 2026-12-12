using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Features.Orders;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S7;

public sealed class CheckoutHttpTests : IClassFixture<S7TestHost>
{
    private readonly S7TestHost _host;

    public CheckoutHttpTests(S7TestHost host) => _host = host;

    private static string Unique(string prefix) => $"{prefix}.{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Confirm_creates_an_order_and_replays_the_same_result_for_the_same_key()
    {
        var (vendor, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("s7.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 25m, 4, "S7 phone", "S7-1");
        _host.SeedShippingRate();

        var (client, csrf) = await _host.CustomerAsync(Unique("s7.buyer"));
        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var firstRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/checkout/confirm")
        {
            Content = JsonContent.Create(new { paymentMethod = "Cod", expectedGrandTotal = 25m }),
        };
        firstRequest.Headers.Add("X-CSRF-TOKEN", csrf);
        firstRequest.Headers.Add("Idempotency-Key", "s7-key-1");
        var first = await client.SendAsync(firstRequest);

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmation = await S4TestSupport.ReadAsync<CheckoutConfirmationDto>(first);
        confirmation.OrderNumber.Should().StartWith("SS-");
        confirmation.VendorOrders.Should().ContainSingle();

        var secondRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/checkout/confirm")
        {
            Content = JsonContent.Create(new { paymentMethod = "Cod", expectedGrandTotal = 25m }),
        };
        secondRequest.Headers.Add("X-CSRF-TOKEN", csrf);
        secondRequest.Headers.Add("Idempotency-Key", "s7-key-1");
        var second = await client.SendAsync(secondRequest);

        second.StatusCode.Should().Be(HttpStatusCode.OK);
        var replay = await S4TestSupport.ReadAsync<CheckoutConfirmationDto>(second);
        replay.OrderId.Should().Be(confirmation.OrderId, "the same key replays the stored result");
    }
}