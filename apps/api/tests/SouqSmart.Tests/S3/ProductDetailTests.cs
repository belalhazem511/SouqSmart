using SouqSmart.Application.Features.Catalog;
using SouqSmart.Tests.S2;

namespace SouqSmart.Tests.S3;

/// <summary>`GET /products/:id`, `GET /products/:id/variants` and `POST /products/compare`.</summary>
public sealed class ProductDetailTests
{
    [Fact]
    public async Task A_published_product_is_readable_by_id_and_by_slug()
    {
        await using var host = new S3TestHost();
        var seed = host.SeedCatalog();
        using var client = host.CreateBrowser();

        var bySlug = await client.GetAsync("/api/v1/products/iphone-15");
        bySlug.StatusCode.Should().Be(HttpStatusCode.OK);

        var detail = await CompanyTestSupport.ReadAsync<ProductDetailDto>(bySlug);

        detail.Card.Id.Should().Be(seed.Iphone);
        detail.Card.Brand!.NameEn.Should().Be("Apple");
        detail.Card.Category.Slug.Should().Be("phones");
        detail.Card.PrimaryImage.Should().NotBeNull();
        detail.Card.PrimaryImage!.Url.Should().BeNull("no storage provider is configured (ADR-12)");
        detail.Card.PriceFrom.Should().BeNull("no offer exists before S5");
        detail.Variants.Should().HaveCount(2);
        detail.Media.Should().HaveCount(1);

        var byId = await client.GetAsync($"/api/v1/products/{seed.Iphone}");

        byId.StatusCode.Should().Be(HttpStatusCode.OK);
        (await CompanyTestSupport.ReadAsync<ProductDetailDto>(byId)).Card.Slug.Should().Be("iphone-15");
    }

    [Fact]
    public async Task A_draft_and_an_unknown_product_are_not_found()
    {
        await using var host = new S3TestHost();
        var seed = host.SeedCatalog();
        using var client = host.CreateBrowser();

        (await client.GetAsync($"/api/v1/products/{seed.DraftPhone}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);

        (await client.GetAsync($"/api/v1/products/{Guid.NewGuid()}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);

        (await client.GetAsync("/api/v1/products/no-such-slug")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Variants_expose_their_attributes_without_an_invented_price()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var response = await client.GetAsync("/api/v1/products/iphone-15/variants");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var variants = await CompanyTestSupport.ReadAsync<VariantDto[]>(response);

        variants.Should().HaveCount(2);
        variants.SelectMany(variant => variant.Attributes)
            .Select(attribute => attribute.Code).Should().OnlyContain(code => code == "color" || code == "storage");
        variants.SelectMany(variant => variant.Attributes)
            .Where(attribute => attribute.Code == "color")
            .Select(attribute => attribute.ValueEn)
            .Should().BeEquivalentTo(["red", "blue"]);
        variants.Should().OnlyContain(variant => variant.PriceFrom == null && variant.AvailableQuantity == 0);
    }

    [Fact]
    public async Task An_in_stock_filter_is_empty_because_there_is_no_inventory_before_s5()
    {
        await using var host = new S3TestHost();
        host.SeedCatalog();
        using var client = host.CreateBrowser();

        var response = await client.GetAsync("/api/v1/products/iphone-15/variants?inStock=true");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await CompanyTestSupport.ReadAsync<VariantDto[]>(response)).Should().BeEmpty();
    }

    [Fact]
    public async Task Compare_returns_the_differentiating_attributes()
    {
        await using var host = new S3TestHost();
        var seed = host.SeedCatalog();
        using var client = host.CreateBrowser();

        var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/api/v1/products/compare")
        {
            Content = JsonContent.Create(new { productIds = new[] { seed.Iphone, seed.Galaxy } }),
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = await CompanyTestSupport.ReadAsync<CompareResultDto>(response);

        result.Products.Should().HaveCount(2);
        result.Attributes.Select(attribute => attribute.Code).Should().BeEquivalentTo(["color", "storage"]);
        // The default variant of the iPhone is red / 128 GB, the Galaxy is blue / 256 GB.
        result.Differentiators.Should().BeEquivalentTo(["color", "storage"]);
    }

    [Fact]
    public async Task Compare_rejects_a_bad_size_and_any_unpublished_id()
    {
        await using var host = new S3TestHost();
        var seed = host.SeedCatalog();
        using var client = host.CreateBrowser();

        var one = await client.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/api/v1/products/compare")
        {
            Content = JsonContent.Create(new { productIds = new[] { seed.Iphone } }),
        });

        one.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var draft = await client.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/api/v1/products/compare")
        {
            Content = JsonContent.Create(new { productIds = new[] { seed.Iphone, seed.DraftPhone } }),
        });

        draft.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
