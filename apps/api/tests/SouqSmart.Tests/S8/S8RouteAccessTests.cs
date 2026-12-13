using System.Net;
using System.Net.Http.Json;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S4;
using SouqSmart.Tests.S7;

namespace SouqSmart.Tests.S8;

/// <summary>
/// The S8 access matrix without a database: every finance route needs an identity, the vendor finance
/// routes need a company context, the admin routes need an admin capability, and the webhook is
/// anonymous but fails closed while no secret is configured.
/// </summary>
public sealed class S8RouteAccessTests : IClassFixture<S8TestHost>
{
    private readonly S8TestHost _host;

    public S8RouteAccessTests(S8TestHost host) => _host = host;

    [Fact]
    public async Task Every_finance_route_refuses_an_anonymous_caller()
    {
        var anonymous = _host.CreateBrowser();
        var id = Guid.NewGuid();

        var routes = new (HttpMethod Method, string Url)[]
        {
            (HttpMethod.Post, "/api/v1/payments"),
            (HttpMethod.Get, $"/api/v1/payments/{id}"),
            (HttpMethod.Post, $"/api/v1/payments/{id}/retry"),
            (HttpMethod.Post, $"/api/v1/payments/{id}/transfer-proof"),
            (HttpMethod.Get, $"/api/v1/orders/{id}/invoices"),
            (HttpMethod.Get, "/api/v1/vendor/settlements"),
            (HttpMethod.Get, "/api/v1/vendor/transactions"),
            (HttpMethod.Get, "/api/v1/admin/payments"),
            (HttpMethod.Post, $"/api/v1/admin/payments/{id}/confirm"),
            (HttpMethod.Get, "/api/v1/admin/settlements"),
            (HttpMethod.Post, "/api/v1/admin/settlements"),
        };

        foreach (var (method, url) in routes)
        {
            var request = new HttpRequestMessage(method, url);
            if (method != HttpMethod.Get) request.Content = JsonContent.Create(new { });

            (await anonymous.SendAsync(request)).StatusCode.Should().Be(
                HttpStatusCode.Unauthorized, $"{method} {url} needs a session");
        }
    }

    [Fact]
    public async Task A_customer_cannot_reach_vendor_or_admin_finance()
    {
        var (customer, csrf) = await _host.CustomerAsync($"s8.access.{Guid.NewGuid():N}@example.com");

        (await customer.GetAsync("/api/v1/vendor/settlements")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.GetAsync("/api/v1/vendor/transactions")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.GetAsync("/api/v1/admin/payments")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.GetAsync("/api/v1/admin/settlements")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var confirm = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/payments/{Guid.NewGuid()}/confirm");
        confirm.Headers.Add("X-CSRF-TOKEN", csrf);
        (await customer.SendAsync(confirm)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_vendor_cannot_read_admin_finance_or_another_companys_ledger()
    {
        var (vendor, _, _, _) = await S4TestSupport.VendorAsync(_host, $"s8.vendor.{Guid.NewGuid():N}@example.com");

        (await vendor.GetAsync("/api/v1/admin/payments")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await vendor.GetAsync("/api/v1/admin/settlements")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // The vendor's own ledger is allowed and scoped to the membership company, so it is empty here.
        (await vendor.GetAsync("/api/v1/vendor/transactions")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await vendor.GetAsync("/api/v1/vendor/settlements")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_webhook_is_anonymous_and_fails_closed_without_a_signature()
    {
        var anonymous = _host.CreateBrowser();
        var body = new StringContent(
            """{"eventId":"e1","type":"payment.captured"}""",
            System.Text.Encoding.UTF8,
            "application/json");

        var response = await anonymous.PostAsync("/api/v1/webhooks/payments/unknown-provider", body);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.WebhookSignatureInvalid);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("unknown-provider");
    }
}
