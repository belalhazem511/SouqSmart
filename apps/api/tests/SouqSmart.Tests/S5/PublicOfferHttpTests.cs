using System.Net;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Offers;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S5;

/// <summary>
/// The anonymous offers read and the "tell me when it is back" route. A paused company disappears
/// from the public list without losing its rows, and a stock alert is accepted once per contact and
/// only for an offer that is actually out of stock.
/// </summary>
public sealed class PublicOfferHttpTests : IClassFixture<S4TestHost>
{
    private readonly S4TestHost _host;

    public PublicOfferHttpTests(S4TestHost host) => _host = host;

    [Fact]
    public async Task Offers_are_public_cheapest_first_and_in_stock_only_filters()
    {
        var (clientA, csrfA, companyA, _) = await S4TestSupport.VendorAsync(_host, "public.a@example.com");
        var (clientB, csrfB, _, _) = await S4TestSupport.VendorAsync(_host, "public.b@example.com");

        var category = _host.SeedCategory($"public-{Guid.NewGuid():N}"[..30], "Public offers");
        var product = _host.SeedCompanyProduct(companyA.Id, category.Id, "Public phone", "PUBLIC");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        // Company A has stock at 120; company B is out of stock at 90.
        var inStock = await CreateOffer(clientA, csrfA, product.Id, variant.Id, 120m, 5);
        var outOfStock = await CreateOffer(clientB, csrfB, product.Id, variant.Id, 90m, 0);

        var anonymous = _host.CreateBrowser();
        var all = await S4TestSupport.ReadAsync<IReadOnlyList<PublicOfferDto>>(
            await anonymous.GetAsync($"/api/v1/products/{product.Id}/offers"));

        all.Select(offer => offer.Id).Should().Equal(outOfStock.Id, inStock.Id);
        all.Select(offer => offer.Price.Amount).Should().Equal(90m, 120m);
        all.Single(offer => offer.Id == outOfStock.Id).AvailableQuantity.Should().Be(0);
        all.Single(offer => offer.Id == inStock.Id).AvailableQuantity.Should().Be(5);

        var inStockOnly = await S4TestSupport.ReadAsync<IReadOnlyList<PublicOfferDto>>(
            await anonymous.GetAsync($"/api/v1/products/{product.Id}/offers?inStockOnly=true"));

        inStockOnly.Select(offer => offer.Id).Should().Equal(inStock.Id);
    }

    [Fact]
    public async Task The_variant_filter_keeps_only_offers_for_that_variant()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "public.variant@example.com");

        var category = _host.SeedCategory($"public-var-{Guid.NewGuid():N}"[..30], "Public variants");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Variant phone", "PVAR");
        var first = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var second = SouqSmart.Domain.Entities.ProductVariant.Create(
            product.Id,
            $"PVAR2-{Guid.NewGuid():N}"[..24],
            "ثانٍ",
            "Second",
            null,
            new Dictionary<string, string>(),
            null,
            null,
            null,
            null,
            true,
            _host.Now);
        _host.Catalog.Variants.Add(second);

        var firstOffer = await CreateOffer(client, csrf, product.Id, first.Id, 100m, 5);
        var secondOffer = await CreateOffer(client, csrf, product.Id, second.Id, 110m, 5);

        var anonymous = _host.CreateBrowser();
        var onlySecond = await S4TestSupport.ReadAsync<IReadOnlyList<PublicOfferDto>>(
            await anonymous.GetAsync($"/api/v1/products/{product.Id}/offers?variantId={second.Id}"));

        onlySecond.Select(offer => offer.Id).Should().Equal(secondOffer.Id);
        onlySecond.Should().NotContain(offer => offer.Id == firstOffer.Id);
    }

    [Fact]
    public async Task A_paused_company_disappears_from_the_public_list_but_keeps_its_row()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "public.paused@example.com");

        var category = _host.SeedCategory($"public-pause-{Guid.NewGuid():N}"[..30], "Public paused");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Paused public", "PPUB");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);
        var offer = await CreateOffer(client, csrf, product.Id, variant.Id, 100m, 5);

        var anonymous = _host.CreateBrowser();
        var visible = await S4TestSupport.ReadAsync<IReadOnlyList<PublicOfferDto>>(
            await anonymous.GetAsync($"/api/v1/products/{product.Id}/offers"));
        visible.Should().ContainSingle(row => row.Id == offer.Id);

        (await CompanyTestSupport.PatchAsync(
            client, "/api/v1/vendor/selling-status", new { sellingPaused = true }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var hidden = await S4TestSupport.ReadAsync<IReadOnlyList<PublicOfferDto>>(
            await anonymous.GetAsync($"/api/v1/products/{product.Id}/offers"));
        hidden.Should().NotContain(row => row.Id == offer.Id);

        // The vendor still sees it: the pause hides the offer, it does not delete it.
        var vendorList = await S4TestSupport.ReadAsync<PaginatedResponse<VendorOfferDto>>(
            await client.GetAsync("/api/v1/vendor/offers?pageSize=100"));
        vendorList.Data.Should().Contain(row => row.Id == offer.Id);
    }

    [Fact]
    public async Task An_anonymous_shopper_can_ask_once_for_a_back_in_stock_alert()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "alert.vendor@example.com");

        var category = _host.SeedCategory($"alert-{Guid.NewGuid():N}"[..30], "Alerts");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Alert phone", "ALERT");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);
        var offer = await CreateOffer(client, csrf, product.Id, variant.Id, 100m, 0);

        var anonymous = _host.CreateBrowser();
        var body = new { offerId = offer.Id, email = "Shopper@Example.com" };

        var created = await S4TestSupport.PostAsync(
            anonymous, $"/api/v1/products/{product.Id}/stock-alerts", body);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var alert = await S4TestSupport.ReadAsync<StockAlertDto>(created);
        alert.OfferId.Should().Be(offer.Id);

        // The store normalizes the e-mail, so a differently-cased retry is the same contact.
        var duplicate = await S4TestSupport.PostAsync(
            anonymous, $"/api/v1/products/{product.Id}/stock-alerts", new { offerId = offer.Id, email = "shopper@example.com" });
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(duplicate)).Code.Should().Be(ErrorCodes.StockAlertExists);
    }

    [Fact]
    public async Task A_stock_alert_needs_a_contact_and_an_out_of_stock_offer()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "alert.bad@example.com");

        var category = _host.SeedCategory($"alert-bad-{Guid.NewGuid():N}"[..30], "Alerts bad");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Bad alert", "BADALERT");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);
        var inStock = await CreateOffer(client, csrf, product.Id, variant.Id, 100m, 3);

        var anonymous = _host.CreateBrowser();

        var noContact = await S4TestSupport.PostAsync(
            anonymous, $"/api/v1/products/{product.Id}/stock-alerts", new { offerId = inStock.Id });
        noContact.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S4TestSupport.ErrorOf(noContact)).Code.Should().Be(ErrorCodes.ValidationError);

        var available = await S4TestSupport.PostAsync(
            anonymous,
            $"/api/v1/products/{product.Id}/stock-alerts",
            new { offerId = inStock.Id, email = "shopper@example.com" });
        available.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(available)).Code.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task A_stock_alert_for_an_offer_of_another_product_is_404()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "alert.cross@example.com");

        var category = _host.SeedCategory($"alert-cross-{Guid.NewGuid():N}"[..30], "Alerts cross");
        var first = _host.SeedCompanyProduct(company.Id, category.Id, "First alert", "AFIRST");
        var second = _host.SeedCompanyProduct(company.Id, category.Id, "Second alert", "ASECOND");
        var firstVariant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == first.Id);
        var offer = await CreateOffer(client, csrf, first.Id, firstVariant.Id, 100m, 0);

        var anonymous = _host.CreateBrowser();
        var response = await S4TestSupport.PostAsync(
            anonymous,
            $"/api/v1/products/{second.Id}/stock-alerts",
            new { offerId = offer.Id, email = "shopper@example.com" });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.NotFound);
    }

    private static async Task<VendorOfferDto> CreateOffer(
        HttpClient client,
        string csrf,
        Guid productId,
        Guid variantId,
        decimal price,
        int initialQuantity)
    {
        var response = await S4TestSupport.PostAsync(
            client,
            $"/api/v1/vendor/products/{productId}/offers",
            new
            {
                variantId,
                price,
                compareAtPrice = (decimal?)null,
                minOrderQuantity = 1,
                maxOrderQuantity = (int?)null,
                initialQuantity,
                lowStockThreshold = 2,
                deliveryEstimateDays = (object?)null,
                publish = true,
            },
            csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        return await S4TestSupport.ReadAsync<VendorOfferDto>(response);
    }
}
