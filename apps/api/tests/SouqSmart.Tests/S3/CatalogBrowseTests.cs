using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S2;

namespace SouqSmart.Tests.S3;

/// <summary>
/// The public browse contract of `GET /products`: visibility (INV-08), cursor paging (OD-20),
/// sort names, and the `attr.&lt;code&gt;` filter rules of `02-catalog-filtering.md`.
/// </summary>
public sealed class CatalogBrowseTests
{
    [Fact]
    public async Task Browse_is_anonymous_and_returns_published_visible_products_only()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var response = await client.GetAsync("/api/v1/products");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var page = await CompanyTestSupport.ReadAsync<CursorPage<ProductCardDto>>(response);

        page.Data.Select(card => card.Slug).Should().BeEquivalentTo(["iphone-15", "galaxy-s24"]);
        page.NextCursor.Should().BeNull();
        page.Limit.Should().Be(CatalogFiltering.DefaultLimit);
    }

    [Fact]
    public async Task A_page_returns_a_cursor_and_the_following_page_uses_it()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var first = await CompanyTestSupport.ReadAsync<CursorPage<ProductCardDto>>(
            await client.GetAsync("/api/v1/products?limit=1"));

        first.Data.Should().HaveCount(1);
        first.NextCursor.Should().NotBeNull("another row exists");
        first.Data[0].Slug.Should().Be("iphone-15", "the newest row comes first by default");

        var second = await CompanyTestSupport.ReadAsync<CursorPage<ProductCardDto>>(
            await client.GetAsync($"/api/v1/products?limit=1&cursor={first.NextCursor}"));

        second.Data.Should().HaveCount(1);
        second.Data[0].Slug.Should().Be("galaxy-s24");
        second.NextCursor.Should().BeNull("that was the last row");
    }

    [Fact]
    public async Task A_cursor_from_another_filter_is_rejected()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var first = await CompanyTestSupport.ReadAsync<CursorPage<ProductCardDto>>(
            await client.GetAsync("/api/v1/products?limit=1"));

        var response = await client.GetAsync($"/api/v1/products?q=phone&limit=1&cursor={first.NextCursor}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CompanyTestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.InvalidCursor);
    }

    [Fact]
    public async Task A_tampered_cursor_is_rejected()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var response = await client.GetAsync("/api/v1/products?cursor=not-a-cursor");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CompanyTestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.InvalidCursor);
    }

    [Fact]
    public async Task An_unknown_sort_and_a_limit_above_the_maximum_are_rejected()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var sort = await client.GetAsync("/api/v1/products?sort=cheapest");
        sort.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CompanyTestSupport.ErrorOf(sort)).Code.Should().Be(ErrorCodes.InvalidSort);

        var limit = await client.GetAsync($"/api/v1/products?limit={CatalogFiltering.MaximumLimit + 1}");
        limit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_short_query_is_a_validation_error()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var response = await client.GetAsync("/api/v1/products?q=a");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CompanyTestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task An_attribute_filter_must_be_satisfied_by_one_variant()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        // `red` is the 128 GB variant and `256` is the blue one: two variants, so no match.
        var split = await CompanyTestSupport.ReadAsync<CursorPage<ProductCardDto>>(
            await client.GetAsync("/api/v1/products?attr.color=red&attr.storage=eq:256"));

        split.Data.Should().BeEmpty();

        // One variant carries both values.
        var together = await CompanyTestSupport.ReadAsync<CursorPage<ProductCardDto>>(
            await client.GetAsync("/api/v1/products?attr.color=blue&attr.storage=gte:200"));

        together.Data.Select(card => card.Slug).Should().BeEquivalentTo(["iphone-15", "galaxy-s24"]);
    }

    [Fact]
    public async Task An_unknown_or_non_filterable_attribute_is_rejected()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var unknown = await client.GetAsync("/api/v1/products?attr.weight=10");
        unknown.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CompanyTestSupport.ErrorOf(unknown)).Code.Should().Be(ErrorCodes.InvalidFilter);

        var notFilterable = await client.GetAsync("/api/v1/products?attr.material=cotton");
        notFilterable.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CompanyTestSupport.ErrorOf(notFilterable)).Code.Should().Be(ErrorCodes.InvalidFilter);

        var badRange = await client.GetAsync("/api/v1/products?attr.color=gte:10");
        badRange.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CompanyTestSupport.ErrorOf(badRange)).Code.Should().Be(ErrorCodes.InvalidFilter);
    }

    [Fact]
    public async Task A_category_filter_includes_its_descendants()
    {
        await using var host = new S3TestHost();
        var seed = host.SeedCatalog();
        using var client = host.CreateBrowser();

        var root = await CompanyTestSupport.ReadAsync<CursorPage<ProductCardDto>>(
            await client.GetAsync($"/api/v1/products?categoryId={seed.Phones}"));

        root.Data.Should().HaveCount(2);

        var unknown = await CompanyTestSupport.ReadAsync<CursorPage<ProductCardDto>>(
            await client.GetAsync($"/api/v1/products?categoryId={Guid.NewGuid()}"));

        unknown.Data.Should().BeEmpty("an unknown category is an empty page on a list route, not a 404");
    }

    [Fact]
    public async Task A_product_in_a_hidden_branch_is_not_listed_or_reachable()
    {
        await using var host = new S3TestHost();
        var seed = host.SeedCatalog();
        using var client = host.CreateBrowser();

        (await CompanyTestSupport.ReadAsync<CursorPage<ProductCardDto>>(
                await client.GetAsync("/api/v1/products")))
            .Data.Select(card => card.Id).Should().NotContain(seed.HiddenPhone);

        var hiddenId = seed.HiddenPhone;

        (await client.GetAsync($"/api/v1/products/{hiddenId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
