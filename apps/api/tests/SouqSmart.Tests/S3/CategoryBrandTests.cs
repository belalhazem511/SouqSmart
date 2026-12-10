using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Tests.S2;

namespace SouqSmart.Tests.S3;

/// <summary>`GET /categories`, `GET /categories/:id/attributes`, `GET /brands`,
/// `GET /brands/:id/products` and `GET /companies/:id/products`.</summary>
public sealed class CategoryBrandTests
{
    [Fact]
    public async Task The_category_tree_hides_an_inactive_branch_and_respects_depth()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var shallow = await CompanyTestSupport.ReadAsync<CategoryTreeDto[]>(
            await client.GetAsync("/api/v1/categories?depth=1"));

        shallow.Select(category => category.Slug).Should().BeEquivalentTo(["electronics"]);
        shallow.Single().Children.Should().BeEmpty();

        var deep = await CompanyTestSupport.ReadAsync<CategoryTreeDto[]>(
            await client.GetAsync("/api/v1/categories?depth=2"));

        deep.Single().Children.Select(category => category.Slug).Should().BeEquivalentTo(["phones"]);
        deep.Single().IconUrl.Should().BeNull("no storage provider is configured (ADR-12)");
    }

    [Fact]
    public async Task The_tree_carries_the_published_product_count_when_asked()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var counted = await CompanyTestSupport.ReadAsync<CategoryTreeDto[]>(
            await client.GetAsync("/api/v1/categories?depth=2&includeCounts=true"));

        counted.Single().Children.Single().ProductCount.Should().Be(2);

        var plain = await CompanyTestSupport.ReadAsync<CategoryTreeDto[]>(
            await client.GetAsync("/api/v1/categories?depth=2&includeCounts=false"));

        plain.Single().Children.Single().ProductCount.Should().Be(0);
    }

    [Fact]
    public async Task Category_attributes_are_the_filter_contract()
    {
        await using var host = new S3TestHost();
        var seed = host.SeedCatalog();
        using var client = host.CreateBrowser();

        var response = await client.GetAsync($"/api/v1/categories/{seed.Phones}/attributes?includeValues=true");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var attributes = await CompanyTestSupport.ReadAsync<CategoryAttributeDto[]>(response);

        attributes.Select(attribute => attribute.Code).Should().BeEquivalentTo(["color", "storage", "material"]);
        attributes.Single(attribute => attribute.Code == "material").IsFilterable.Should().BeFalse();
        attributes.Single(attribute => attribute.Code == "color").Values.Should().HaveCount(2);
        attributes.Should().OnlyContain(attribute => attribute.Group == null);

        var hidden = await client.GetAsync($"/api/v1/categories/{seed.HiddenChild}/attributes");

        hidden.StatusCode.Should().Be(HttpStatusCode.NotFound, "an inactive branch is not public");
    }

    [Fact]
    public async Task Brands_list_active_brands_only_and_count_their_products()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var page = await CompanyTestSupport.ReadAsync<PaginatedResponse<BrandDto>>(
            await client.GetAsync("/api/v1/brands"));

        page.Data.Select(brand => brand.Slug).Should().BeEquivalentTo(["apple"]);
        page.Data.Single().ProductCount.Should().Be(1);
        page.Data.Single().IsVerified.Should().BeTrue();
        page.Data.Single().LogoUrl.Should().BeNull("no storage provider is configured (ADR-12)");

        var search = await CompanyTestSupport.ReadAsync<PaginatedResponse<BrandDto>>(
            await client.GetAsync("/api/v1/brands?q=app"));

        search.Data.Should().HaveCount(1);

        var letter = await CompanyTestSupport.ReadAsync<PaginatedResponse<BrandDto>>(
            await client.GetAsync("/api/v1/brands?letter=z"));

        letter.Data.Should().BeEmpty();
        letter.TotalCount.Should().Be(0, "the letter filter matched nothing");
        page.TotalCount.Should().Be(1, "an archived brand is outside the public list");
    }

    [Fact]
    public async Task Brand_products_use_the_same_browse_query()
    {
        await using var host = new S3TestHost();
        var seed = host.SeedCatalog();
        using var client = host.CreateBrowser();

        var page = await CompanyTestSupport.ReadAsync<CursorPage<ProductCardDto>>(
            await client.GetAsync($"/api/v1/brands/{seed.Apple}/products"));

        page.Data.Select(card => card.Slug).Should().BeEquivalentTo(["iphone-15"]);

        (await client.GetAsync($"/api/v1/brands/{Guid.NewGuid()}/products")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);

        var archived = await client.GetAsync("/api/v1/brands/retired/products");

        archived.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Company_products_need_an_approved_company_and_published_rows()
    {
        await using var host = new S3TestHost();
        var seed = host.SeedCatalog();

        await CompanyTestSupport.SignInAsync(host, "catalog.vendor@example.com");
        await CompanyTestSupport.SignInAsync(host, "catalog.draft@example.com");

        var (company, _) = await host.SeedCompanyAsync("catalog.vendor@example.com");
        var (draftCompany, _) = await host.SeedCompanyAsync("catalog.draft@example.com", approved: false);

        host.SeedProduct(
            "company-phone", seed.Phones, companyId: company.Id, nameEn: "Company phone", sku: "COMPANY");

        using var client = host.CreateBrowser();

        var page = await CompanyTestSupport.ReadAsync<CursorPage<ProductCardDto>>(
            await client.GetAsync($"/api/v1/companies/{company.Id}/products"));

        page.Data.Select(card => card.Slug).Should().BeEquivalentTo(["company-phone"]);

        (await client.GetAsync($"/api/v1/companies/{seed.Phones}/products")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "that id is not a company");

        (await client.GetAsync($"/api/v1/companies/{draftCompany.Id}/products")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "a company that is not approved is not public (S2 rule)");
    }
}
