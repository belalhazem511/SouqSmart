using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Application.Features.Catalog.Governance;
using SouqSmart.Domain.Entities;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S5;

/// <summary>
/// The price surface over HTTP: a vendor sets an offer through the API, and the public catalog
/// reads show it. The card price, the seller count and the stock flag come from those offers, and
/// `price_asc`/`price_desc` order on the cheapest offer.
/// </summary>
public sealed class ProductPriceHttpTests : IClassFixture<S4TestHost>
{
    private readonly S4TestHost _host;

    public ProductPriceHttpTests(S4TestHost host) => _host = host;

    [Fact]
    public async Task A_priced_offer_through_the_api_is_visible_in_the_catalog_with_the_right_order()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "priced-offers@example.com");

        var category = _host.SeedCategory($"price-http-{Guid.NewGuid():N}"[..30], "Price HTTP");

        var dear = _host.SeedCompanyProduct(company.Id, category.Id, "Dear phone", "DEAR");
        var cheap = _host.SeedCompanyProduct(company.Id, category.Id, "Cheap phone", "CHEAP");

        var dearVariants = _host.Catalog.Variants
            .Where(variant => variant.ProductId == dear.Id)
            .OrderBy(variant => variant.Sku, StringComparer.Ordinal)
            .ToArray();

        // A second variant of the same product, so the vendor page can show two offers.
        var secondVariant = ProductVariant.Create(
            dear.Id,
            $"DEAR-2-{Guid.NewGuid():N}"[..24],
            "نسخة ثانية",
            "Dear 256",
            null,
            new Dictionary<string, string>(),
            null,
            null,
            null,
            null,
            false,
            DateTimeOffset.UtcNow);

        _host.Catalog.Variants.Add(secondVariant);

        // 100 for the first variant, 150 for the second, and 50 for a product with no stock.
        (await CreateOfferAsync(client, csrf, dear.Id, dearVariants[0].Id, 100m, 7)).Should().Be(HttpStatusCode.Created);
        (await CreateOfferAsync(client, csrf, dear.Id, secondVariant.Id, 150m, 3)).Should().Be(HttpStatusCode.Created);
        (await CreateOfferAsync(client, csrf, cheap.Id, _host.Catalog.Variants.Single(v => v.ProductId == cheap.Id).Id, 50m, 0))
            .Should().Be(HttpStatusCode.Created);

        // The vendor page counts this company's own offers for each product.
        var vendorPage = await S4TestSupport.ReadAsync<PaginatedResponse<VendorProductDto>>(
            await client.GetAsync("/api/v1/vendor/products?pageSize=100"));

        vendorPage.Data.Single(row => row.Id == dear.Id).OfferCount.Should().Be(2);
        vendorPage.Data.Single(row => row.Id == cheap.Id).OfferCount.Should().Be(1);

        var ascending = await CatalogAsync(client, category.Id, "price_asc");

        ascending.Data.Select(card => card.Id).Should().Equal(cheap.Id, dear.Id);

        var dearCard = ascending.Data.Single(card => card.Id == dear.Id);
        dearCard.PriceFrom!.Amount.Should().Be(100m);
        dearCard.PriceTo!.Amount.Should().Be(150m);
        dearCard.Currency.Should().Be("EGP");
        dearCard.SellerCount.Should().Be(1);
        dearCard.InStock.Should().BeTrue();

        var cheapCard = ascending.Data.Single(card => card.Id == cheap.Id);
        cheapCard.PriceFrom!.Amount.Should().Be(50m);
        cheapCard.InStock.Should().BeFalse("the offer carries no stock");

        var descending = await CatalogAsync(client, category.Id, "price_desc");

        descending.Data.Select(card => card.Id).Should().Equal(dear.Id, cheap.Id);
    }

    private static async Task<HttpStatusCode> CreateOfferAsync(
        HttpClient client,
        string csrf,
        Guid productId,
        Guid variantId,
        decimal price,
        int initialQuantity) =>
        (await S4TestSupport.PostAsync(
            client,
            $"/api/v1/vendor/products/{productId}/offers",
            new { variantId, price, initialQuantity },
            csrf)).StatusCode;

    private static async Task<CursorPage<ProductCardDto>> CatalogAsync(
        HttpClient client,
        Guid categoryId,
        string sort)
    {
        var response = await client.GetAsync($"/api/v1/products?categoryId={categoryId}&sort={sort}&limit=10");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return (await response.Content.ReadFromJsonAsync<CursorPage<ProductCardDto>>())!;
    }
}
