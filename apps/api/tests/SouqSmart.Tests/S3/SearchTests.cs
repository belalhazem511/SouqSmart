using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S2;

namespace SouqSmart.Tests.S3;

/// <summary>`GET /search`: one normalized query across products, brands and categories (OD-28).</summary>
public sealed class SearchTests
{
    [Fact]
    public async Task Search_matches_an_arabic_name_after_normalization()
    {
        await using var host = new S3TestHost();
        var seed = host.SeedCatalog();

        // The stored name starts with `آ`; the query starts with `ا`. OD-28 unifies them.
        var arabic = Product.Create(
            "aifon-pro", "آيفون برو", "Aifon Pro", "قصير", "Short", "كامل", "Full",
            null, seed.Phones, null, host.Now);

        host.Catalog.Products.Add(arabic);
        host.Catalog.Variants.Add(ProductVariant.Create(
            arabic.Id, "AIFON", "آيفون برو", "Aifon Pro", null, new Dictionary<string, string>(),
            null, null, null, null, true, host.Now));
        host.Catalog.Media.Add(ProductMedia.Create(
            arabic.Id, Guid.NewGuid(), ProductMediaType.Image, 0, null, null, true, host.Now));

        arabic.Publish(hasActiveVariant: true, hasPrimaryImage: true, host.Now);

        using var client = host.CreateBrowser();

        var response = await client.GetAsync("/api/v1/search?q=ايفون");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await CompanyTestSupport.ReadAsync<SearchResultDto>(response);

        result.Products.Data.Select(card => card.Slug).Should().BeEquivalentTo(["aifon-pro"]);
    }

    [Fact]
    public async Task Search_returns_products_brands_and_categories_with_a_product_count()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var result = await CompanyTestSupport.ReadAsync<SearchResultDto>(
            await client.GetAsync("/api/v1/search?q=phone&type=all"));

        result.Products.Data.Should().NotBeEmpty();
        result.TotalApprox.Should().Be(result.Products.Data.Count, "the fixture has one page of matches");
        result.Brands.Select(brand => brand.Slug).Should().NotContain("retired");
        result.Categories.Should().OnlyContain(category => category.Slug != "hidden");
        result.Suggestions.Should().NotBeEmpty();
    }

    [Fact]
    public async Task A_type_filter_narrows_the_sections()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var brands = await CompanyTestSupport.ReadAsync<SearchResultDto>(
            await client.GetAsync("/api/v1/search?q=app&type=brand"));

        brands.Products.Data.Should().BeEmpty();
        brands.Brands.Should().HaveCount(1);
        brands.Brands.Single().Slug.Should().Be("apple");
        brands.TotalApprox.Should().Be(0);
    }

    [Fact]
    public async Task A_short_query_and_an_unknown_type_are_rejected()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var shortQuery = await client.GetAsync("/api/v1/search?q=a");

        shortQuery.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CompanyTestSupport.ErrorOf(shortQuery)).Code.Should().Be(ErrorCodes.ValidationError);

        var unknownType = await client.GetAsync("/api/v1/search?q=phone&type=offer");

        unknownType.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
