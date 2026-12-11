using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Offers;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S5;

/// <summary>
/// The access rules that apply to every S5 vendor route, not to one of them: no anonymous caller,
/// no signed-in customer without a company context, and a pause that belongs to one company only.
/// The per-route cross-tenant tests live next to their route
/// (<see cref="VendorOfferHttpSecurityTests"/>, <see cref="VendorInventoryHttpSecurityTests"/>,
/// <see cref="PublicOfferHttpTests"/>).
/// </summary>
public sealed class S5RouteAccessTests : IClassFixture<S4TestHost>
{
    private readonly S4TestHost _host;

    public S5RouteAccessTests(S4TestHost host) => _host = host;

    [Fact]
    public async Task Every_S5_vendor_route_refuses_an_anonymous_caller()
    {
        var anonymous = _host.CreateBrowser();
        var offerId = Guid.NewGuid();
        var inventoryId = Guid.NewGuid();

        var routes = new (HttpMethod Method, string Url)[]
        {
            (HttpMethod.Get, "/api/v1/vendor/offers"),
            (HttpMethod.Post, $"/api/v1/vendor/products/{Guid.NewGuid()}/offers"),
            (HttpMethod.Patch, $"/api/v1/vendor/offers/{offerId}"),
            (HttpMethod.Post, $"/api/v1/vendor/offers/{offerId}/archive"),
            (HttpMethod.Get, "/api/v1/vendor/inventory"),
            (HttpMethod.Patch, $"/api/v1/vendor/inventory/{inventoryId}"),
            (HttpMethod.Patch, "/api/v1/vendor/selling-status"),
        };

        foreach (var (method, url) in routes)
        {
            var request = new HttpRequestMessage(method, url);

            if (method != HttpMethod.Get)
            {
                request.Content = JsonContent.Create(new { });
            }

            (await anonymous.SendAsync(request)).StatusCode.Should().Be(
                HttpStatusCode.Unauthorized, $"{method} {url} must need a session");
        }

        // The anonymous S5 route stays reachable: a missing product is 404, never 401.
        (await anonymous.GetAsync($"/api/v1/products/{Guid.NewGuid()}/offers"))
            .StatusCode.Should().NotBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Every_S5_vendor_route_refuses_a_customer_without_a_company()
    {
        var (customer, csrf) = await S4TestSupport.CustomerAsync(_host, "s5.customer@example.com");
        var offerId = Guid.NewGuid();
        var inventoryId = Guid.NewGuid();

        var routes = new (HttpMethod Method, string Url)[]
        {
            (HttpMethod.Get, "/api/v1/vendor/offers"),
            (HttpMethod.Post, $"/api/v1/vendor/products/{Guid.NewGuid()}/offers"),
            (HttpMethod.Patch, $"/api/v1/vendor/offers/{offerId}"),
            (HttpMethod.Post, $"/api/v1/vendor/offers/{offerId}/archive"),
            (HttpMethod.Get, "/api/v1/vendor/inventory"),
            (HttpMethod.Patch, $"/api/v1/vendor/inventory/{inventoryId}"),
            (HttpMethod.Patch, "/api/v1/vendor/selling-status"),
        };

        foreach (var (method, url) in routes)
        {
            var response = method switch
            {
                _ when method == HttpMethod.Get => await customer.GetAsync(url),
                _ when method == HttpMethod.Patch => await CompanyTestSupport.PatchAsync(
                    customer, url, new { price = 1m, adjustBy = 1, reason = "received", sellingPaused = true }, csrf),
                _ => await S4TestSupport.PostAsync(customer, url, new { }, csrf),
            };

            response.StatusCode.Should().Be(
                HttpStatusCode.Forbidden, $"{method} {url} must need a vendor company");
            (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.Forbidden);
        }
    }

    [Fact]
    public async Task Pausing_one_company_does_not_pause_another()
    {
        var (clientA, csrfA, companyA, _) = await S4TestSupport.VendorAsync(_host, "s5.pause.a@example.com");
        var (clientB, csrfB, companyB, _) = await S4TestSupport.VendorAsync(_host, "s5.pause.b@example.com");

        var category = _host.SeedCategory($"s5-pause-{Guid.NewGuid():N}"[..30], "Pause isolation");
        var productB = _host.SeedCompanyProduct(companyB.Id, category.Id, "Beta pause", "BPAUSE");
        var variantB = _host.Catalog.Variants.Single(candidate => candidate.ProductId == productB.Id);

        var createdB = await S4TestSupport.PostAsync(
            clientB, $"/api/v1/vendor/products/{productB.Id}/offers", OfferBody(variantB.Id), csrfB);
        createdB.StatusCode.Should().Be(HttpStatusCode.Created);
        var offerB = await S4TestSupport.ReadAsync<VendorOfferDto>(createdB);

        (await CompanyTestSupport.PatchAsync(
            clientA, "/api/v1/vendor/selling-status", new { sellingPaused = true }, csrfA))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        // B is untouched by A's pause and can still write its own offer and stock.
        (await CompanyTestSupport.PatchAsync(
            clientB, $"/api/v1/vendor/offers/{offerB.Id}", new { price = 99m }, csrfB))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var inventoryB = _host.Offers.Inventories.Single(row => row.SellerOfferId == offerB.Id);
        (await CompanyTestSupport.PatchAsync(
            clientB, $"/api/v1/vendor/inventory/{inventoryB.Id}", new { adjustBy = 1, reason = "received" }, csrfB))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        // A is paused: its own write is refused with the offer-specific code.
        var categoryA = _host.SeedCategory($"s5-pause-a-{Guid.NewGuid():N}"[..30], "Pause isolation A");
        var productA = _host.SeedCompanyProduct(companyA.Id, categoryA.Id, "Alpha pause", "APAUSE");
        var variantA = _host.Catalog.Variants.Single(candidate => candidate.ProductId == productA.Id);

        var pausedA = await S4TestSupport.PostAsync(
            clientA, $"/api/v1/vendor/products/{productA.Id}/offers", OfferBody(variantA.Id), csrfA);

        pausedA.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S4TestSupport.ErrorOf(pausedA)).Code.Should().Be(ErrorCodes.SellingPaused);
    }

    private static object OfferBody(Guid variantId) => new
    {
        variantId,
        price = 100m,
        compareAtPrice = (decimal?)null,
        minOrderQuantity = 1,
        maxOrderQuantity = (int?)null,
        initialQuantity = 5,
        lowStockThreshold = 2,
        deliveryEstimateDays = (object?)null,
        publish = true,
    };
}
