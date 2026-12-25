using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Offers;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S5;

/// <summary>
/// The vendor offer routes over HTTP. The selling company is only ever the session membership, so
/// a foreign row is indistinguishable from a missing one; writes need an approved, unpaused
/// owner/manager company; and the write budget answers 429 with the shared envelope.
/// </summary>
public sealed class VendorOfferHttpSecurityTests : IClassFixture<S4TestHost>
{
    private const string Offers = "/api/v1/vendor/offers";

    private readonly S4TestHost _host;

    public VendorOfferHttpSecurityTests(S4TestHost host) => _host = host;

    [Fact]
    public async Task A_foreign_offer_is_not_listed_and_is_404_like_a_missing_row()
    {
        var (clientA, csrfA, _, _) = await S4TestSupport.VendorAsync(_host, "offers.a@example.com");
        var (clientB, csrfB, companyB, _) = await S4TestSupport.VendorAsync(_host, "offers.b@example.com");

        var category = _host.SeedCategory($"offers-{Guid.NewGuid():N}"[..30], "Offers");
        var product = _host.SeedCompanyProduct(companyB.Id, category.Id, "Beta phone", "BETA");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var created = await S4TestSupport.PostAsync(
            clientB, $"/api/v1/vendor/products/{product.Id}/offers", OfferBody(variant.Id), csrfB);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var offer = await S4TestSupport.ReadAsync<VendorOfferDto>(created);

        var listA = await S4TestSupport.ReadAsync<PaginatedResponse<VendorOfferDto>>(
            await clientA.GetAsync($"{Offers}?pageSize=100"));
        listA.Data.Should().NotContain(row => row.Id == offer.Id);

        var foreign = await CompanyTestSupport.PatchAsync(
            clientA, $"{Offers}/{offer.Id}", new { price = 1m }, csrfA);
        var missing = await CompanyTestSupport.PatchAsync(
            clientA, $"{Offers}/{Guid.NewGuid()}", new { price = 1m }, csrfA);

        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await S4TestSupport.ErrorOf(foreign)).Should().BeEquivalentTo(await S4TestSupport.ErrorOf(missing));

        var archiveForeign = await S4TestSupport.PostAsync(
            clientA, $"{Offers}/{offer.Id}/archive", new { }, csrfA);
        archiveForeign.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // The owning company still sees the row: only the session company scopes the read.
        var listB = await S4TestSupport.ReadAsync<PaginatedResponse<VendorOfferDto>>(
            await clientB.GetAsync($"{Offers}?pageSize=100"));
        listB.Data.Should().Contain(row => row.Id == offer.Id);
    }

    [Fact]
    public async Task Anonymous_and_customer_callers_are_refused()
    {
        var anonymous = _host.CreateBrowser();
        (await anonymous.GetAsync(Offers)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var (customer, csrf) = await S4TestSupport.CustomerAsync(_host, "offers.customer@example.com");
        var list = await customer.GetAsync(Offers);

        list.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S4TestSupport.ErrorOf(list)).Code.Should().Be(ErrorCodes.Forbidden);

        var create = await S4TestSupport.PostAsync(
            customer,
            $"/api/v1/vendor/products/{Guid.NewGuid()}/offers",
            new { variantId = Guid.NewGuid(), price = 10m },
            csrf);

        create.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_unapproved_company_can_read_but_cannot_write()
    {
        var (client, csrf, _, _) = await S4TestSupport.VendorAsync(
            _host, "offers.pending@example.com", approved: false);

        (await client.GetAsync(Offers)).StatusCode.Should().Be(HttpStatusCode.OK);

        var category = _host.SeedCategory($"offers-pending-{Guid.NewGuid():N}"[..30], "Offers pending");
        var product = _host.SeedCompanyProduct(Guid.NewGuid(), category.Id, "Pending phone", "PEND");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var response = await S4TestSupport.PostAsync(
            client, $"/api/v1/vendor/products/{product.Id}/offers", OfferBody(variant.Id), csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.CompanyNotActive);
    }

    [Fact]
    public async Task A_paused_company_can_read_but_its_offer_and_stock_writes_are_paused()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "offers.paused@example.com");

        var category = _host.SeedCategory($"offers-paused-{Guid.NewGuid():N}"[..30], "Offers paused");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Paused phone", "PAUSE");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var created = await S4TestSupport.PostAsync(
            client, $"/api/v1/vendor/products/{product.Id}/offers", OfferBody(variant.Id), csrf);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var offer = await S4TestSupport.ReadAsync<VendorOfferDto>(created);

        var paused = await CompanyTestSupport.PatchAsync(
            client, "/api/v1/vendor/selling-status", new { sellingPaused = true }, csrf);
        paused.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S4TestSupport.ReadAsync<SellingStatusDto>(paused)).SellingPaused.Should().BeTrue();

        (await client.GetAsync(Offers)).StatusCode.Should().Be(HttpStatusCode.OK);

        var patch = await CompanyTestSupport.PatchAsync(
            client, $"{Offers}/{offer.Id}", new { price = 15m }, csrf);
        patch.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S4TestSupport.ErrorOf(patch)).Code.Should().Be(ErrorCodes.SellingPaused);

        var inventoryId = _host.Offers.Inventories.Single(row => row.SellerOfferId == offer.Id).Id;
        var stock = await CompanyTestSupport.PatchAsync(
            client,
            $"/api/v1/vendor/inventory/{inventoryId}",
            new { adjustBy = 1, reason = "received" },
            csrf);
        stock.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S4TestSupport.ErrorOf(stock)).Code.Should().Be(ErrorCodes.SellingPaused);

        var resumed = await CompanyTestSupport.PatchAsync(
            client, "/api/v1/vendor/selling-status", new { sellingPaused = false }, csrf);
        resumed.StatusCode.Should().Be(HttpStatusCode.OK);

        (await CompanyTestSupport.PatchAsync(client, $"{Offers}/{offer.Id}", new { price = 15m }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_second_offer_for_the_same_variant_is_409()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "offers.duplicate@example.com");

        var category = _host.SeedCategory($"offers-dup-{Guid.NewGuid():N}"[..30], "Offers duplicate");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Duplicate phone", "DUPE");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        (await S4TestSupport.PostAsync(
            client, $"/api/v1/vendor/products/{product.Id}/offers", OfferBody(variant.Id), csrf))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        var second = await S4TestSupport.PostAsync(
            client, $"/api/v1/vendor/products/{product.Id}/offers", OfferBody(variant.Id), csrf);

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(second)).Code.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task An_offer_on_an_unpublished_product_is_refused()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "offers.draft@example.com");

        var category = _host.SeedCategory($"offers-draft-{Guid.NewGuid():N}"[..30], "Offers draft");
        var draft = SouqSmart.Domain.Entities.Product.Create(
            $"draft-{Guid.NewGuid():N}",
            "مسودة عربي",
            "Draft product",
            "وصف قصير",
            "Short description",
            "وصف كامل",
            "Full description",
            null,
            category.Id,
            company.Id,
            _host.Now);
        _host.Catalog.Products.Add(draft);

        var variant = SouqSmart.Domain.Entities.ProductVariant.Create(
            draft.Id,
            $"DRAFT-{Guid.NewGuid():N}"[..24],
            "مسودة",
            "Draft",
            null,
            new Dictionary<string, string>(),
            null,
            null,
            null,
            null,
            true,
            _host.Now);
        _host.Catalog.Variants.Add(variant);

        var response = await S4TestSupport.PostAsync(
            client, $"/api/v1/vendor/products/{draft.Id}/offers", OfferBody(variant.Id), csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.ProductNotPublished);
    }

    [Fact]
    public async Task The_offer_write_budget_is_enforced_with_the_shared_envelope()
    {
        await using var host = new TightOfferWriteHost();
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(host, "offers.limit@example.com");

        var category = host.SeedCategory($"offers-limit-{Guid.NewGuid():N}"[..30], "Offers limit");
        var product = host.SeedCompanyProduct(company.Id, category.Id, "Limited phone", "LIMIT");
        var variant = host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        // The write bucket holds two tokens: the create spends one, the first update the second.
        var created = await S4TestSupport.PostAsync(
            client, $"/api/v1/vendor/products/{product.Id}/offers", OfferBody(variant.Id), csrf);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var offer = await S4TestSupport.ReadAsync<VendorOfferDto>(created);

        (await CompanyTestSupport.PatchAsync(client, $"{Offers}/{offer.Id}", new { price = 11m }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var blocked = await CompanyTestSupport.PatchAsync(
            client, $"{Offers}/{offer.Id}", new { price = 12m }, csrf);

        blocked.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        blocked.Headers.RetryAfter.Should().NotBeNull();
        (await blocked.Content.ReadFromJsonAsync<ErrorResponse>())!.Code.Should().Be(ErrorCodes.RateLimited);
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

    private sealed class TightOfferWriteHost : S4TestHost
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);

            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimits:Writes:Burst"] = "2",
                    ["RateLimits:Writes:ReplenishmentSeconds"] = "86400",
                    ["RateLimits:Writes:TokensPerMinute"] = "2",
                }));
        }
    }
}
