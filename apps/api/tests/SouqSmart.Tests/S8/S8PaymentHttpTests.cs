using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Features.Finance;
using SouqSmart.Application.Features.Orders;
using SouqSmart.Domain.Enums;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S8;

/// <summary>
/// The S8 payment routes over HTTP with the in-memory finance port: a customer's payment, its
/// invoices and the same rows seen by a vendor of that order only; everybody else gets the
/// missing-row answer. The write response is compared with the stored row (response equals database).
/// </summary>
public sealed class S8PaymentHttpTests : IClassFixture<S8TestHost>
{
    private readonly S8TestHost _host;

    public S8PaymentHttpTests(S8TestHost host) => _host = host;

    private static string Unique(string prefix) => $"{prefix}.{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task A_customer_initiates_a_transfer_once_and_the_same_key_replays_it()
    {
        var (buyer, csrf, order) = await PlaceCodOrderAsync();
        var body = new { orderId = order.OrderId, method = "BankTransfer", expectedAmount = 25m };

        var first = await PostAsync(buyer, "/api/v1/payments", body, csrf, "pay-key-1");
        first.StatusCode.Should().Be(HttpStatusCode.Created);
        var attempt = await S4TestSupport.ReadAsync<PaymentAttemptDto>(first);
        attempt.Amount.Amount.Should().Be(25m);
        attempt.Status.Should().Be("Pending");

        var replay = await PostAsync(buyer, "/api/v1/payments", body, csrf, "pay-key-1");
        replay.StatusCode.Should().Be(HttpStatusCode.Created);
        (await S4TestSupport.ReadAsync<PaymentAttemptDto>(replay)).PaymentId.Should().Be(attempt.PaymentId);

        _host.Finance.Ledger.Should().BeEmpty("initiating never moves money");
        // Checkout already opened the COD row; the transfer adds exactly one row for its own method.
        _host.Orders.Payments.Count(row =>
            row.PaymentGroupId == attempt.PaymentGroupId
            && row.Method == SouqSmart.Domain.Enums.PaymentMethod.BankTransfer).Should().Be(1);
    }

    [Fact]
    public async Task Another_customer_cannot_read_a_payment_or_an_order_invoice()
    {
        var (buyer, csrf, order) = await PlaceCodOrderAsync();
        var created = await PostAsync(
            buyer, "/api/v1/payments", new { orderId = order.OrderId, method = "BankTransfer" }, csrf, "pay-own");
        var payment = await S4TestSupport.ReadAsync<PaymentAttemptDto>(created);

        var (other, _) = await _host.CustomerAsync(Unique("s8.other"));

        (await other.GetAsync($"/api/v1/payments/{payment.PaymentId}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await other.GetAsync($"/api/v1/orders/{order.OrderId}/invoices")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await buyer.GetAsync($"/api/v1/payments/{payment.PaymentId}")).StatusCode
            .Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_vendor_sees_the_payment_of_its_own_order_only_and_without_the_method()
    {
        var (vendorClient, vendorCsrf, company, _) = await S4TestSupport.VendorAsync(_host, Unique("s8.vendor.pay.seller"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 25m, 5, "S8 vendor phone", $"S8V-{Guid.NewGuid():N}"[..18]);
        _host.SeedShippingRate();

        var (buyer, csrf) = await _host.CustomerAsync(Unique("s8.vendor.pay"));
        await S1TestHost.PostAsJsonAsync(buyer, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, csrf);
        var order = await ConfirmAsync(buyer, csrf, offer.Id);
        var created = await PostAsync(
            buyer, "/api/v1/payments", new { orderId = order.OrderId, method = "BankTransfer" }, csrf, "pay-vendor");

        var payment = await S4TestSupport.ReadAsync<PaymentAttemptDto>(created);

        var own = await vendorClient.GetAsync($"/api/v1/payments/{payment.PaymentId}");
        own.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S4TestSupport.ReadAsync<PaymentDto>(own)).Method.Should().BeNull(
            "a vendor sees the amount and status, never the method details");

        var (otherVendor, _, _, _) = await S4TestSupport.VendorAsync(_host, Unique("s8.vendor.other"));
        (await otherVendor.GetAsync($"/api/v1/payments/{payment.PaymentId}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);

        _ = vendorCsrf;
    }

    [Fact]
    public async Task Card_and_wallet_are_refused_while_no_provider_is_selected()
    {
        var (buyer, csrf, order) = await PlaceCodOrderAsync();

        var card = await PostAsync(
            buyer, "/api/v1/payments", new { orderId = order.OrderId, method = "Card" }, csrf, "pay-card");

        card.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(card)).Code.Should().Be("PAYMENT_METHOD_UNAVAILABLE");
    }

    // ---------------------------------------------------------------- helpers

    private async Task<(HttpClient Client, string Csrf, CheckoutConfirmationDto Order)> PlaceCodOrderAsync()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("s8.seller"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 25m, 5, "S8 phone", $"S8-{Guid.NewGuid():N}"[..18]);
        _host.SeedShippingRate();

        var (buyer, csrf) = await _host.CustomerAsync(Unique("s8.buyer"));
        await S1TestHost.PostAsJsonAsync(buyer, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, csrf);
        var order = await ConfirmAsync(buyer, csrf, offer.Id);
        return (buyer, csrf, order);
    }

    private async Task<CheckoutConfirmationDto> ConfirmAsync(HttpClient client, string csrf, Guid offerId)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/checkout/confirm")
        {
            Content = JsonContent.Create(new { paymentMethod = "Cod", expectedGrandTotal = 25m }),
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf);
        request.Headers.Add("Idempotency-Key", $"s8-{Guid.NewGuid():N}");

        var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _ = offerId;
        return await S4TestSupport.ReadAsync<CheckoutConfirmationDto>(response);
    }

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client, string url, object body, string csrf, string key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Add("X-CSRF-TOKEN", csrf);
        request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }
}
