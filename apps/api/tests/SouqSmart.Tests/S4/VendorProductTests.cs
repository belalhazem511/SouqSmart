using System.Net;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Governance;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Tests.S4;

/// <summary>
/// The vendor catalog contract: company scope from the session only (INV-03), review-only
/// publication (INV-15), and the explicit refusal of offer fields until S5.
/// </summary>
public sealed class VendorProductTests : IClassFixture<S4TestHost>
{
    private readonly S4TestHost _host;

    public VendorProductTests(S4TestHost host) => _host = host;

    [Fact]
    public async Task List_returns_only_the_submitting_company_rows()
    {
        var (clientA, csrfA, companyA, _) = await S4TestSupport.VendorAsync(_host, "a-list@example.com");
        var (_, _, companyB, _) = await S4TestSupport.VendorAsync(_host, "b-list@example.com");

        var phones = _host.SeedCategory($"phones-list-{Guid.NewGuid():N}"[..30], "Phones list");
        _host.SeedCompanyProduct(companyA.Id, phones.Id, "Mine phone", "MINE");
        _host.SeedCompanyProduct(companyB.Id, phones.Id, "Theirs phone", "THEIRS");

        var response = await clientA.GetAsync("/api/v1/vendor/products?pageSize=50");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await S4TestSupport.ReadAsync<PaginatedResponse<VendorProductDto>>(response);
        body.Data.Should().NotBeEmpty();
        body.Data.Should().OnlyContain(item => item.NameEn != "Theirs phone");
        body.Data.Should().Contain(item => item.NameEn == "Mine phone");
        _ = csrfA;
    }

    [Fact]
    public async Task Patch_another_companys_product_is_404_with_the_same_body_as_a_missing_row()
    {
        var (clientA, csrfA, _, _) = await S4TestSupport.VendorAsync(_host, "a-cross2@example.com");
        var (_, _, companyB, _) = await S4TestSupport.VendorAsync(_host, "b-cross2@example.com");

        var phones = _host.SeedCategory($"phones-cross2-{Guid.NewGuid():N}"[..30], "Phones cross 2");
        var foreign = _host.SeedCompanyProduct(companyB.Id, phones.Id, "Foreign phone 2", "FOREIGN2");

        var foreignResponse = await S2.CompanyTestSupport.PatchAsync(
            clientA, $"/api/v1/vendor/products/{foreign.Id}", new { nameEn = "Hijacked" }, csrfA);
        var missingResponse = await S2.CompanyTestSupport.PatchAsync(
            clientA, $"/api/v1/vendor/products/{Guid.NewGuid()}", new { nameEn = "Hijacked" }, csrfA);

        foreignResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        missingResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var foreignCode = (await S4TestSupport.ErrorOf(foreignResponse)).Code;
        var missingCode = (await S4TestSupport.ErrorOf(missingResponse)).Code;
        foreignCode.Should().Be(missingCode);

        foreign.NameEn.Should().Be("Foreign phone 2");
    }

    [Fact]
    public async Task Unauthenticated_calls_are_401_and_a_customer_context_is_403()
    {
        var anonymous = _host.CreateBrowser(withOrigin: false);
        (await anonymous.GetAsync("/api/v1/vendor/products")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var (customer, _) = await S4TestSupport.CustomerAsync(_host, "customer-vendor@example.com");
        (await customer.GetAsync("/api/v1/vendor/products")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_company_that_is_not_approved_cannot_create_a_product()
    {
        var (client, csrf, _, ownerId) = await S4TestSupport.VendorAsync(
            _host, "pending-vendor@example.com", approved: false);

        var phones = _host.SeedCategory($"phones-pending-{Guid.NewGuid():N}"[..30], "Phones pending");
        var file = _host.SeedOwnedFile(ownerId);

        var response = await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products",
            S4TestSupport.ProductBody(phones.Id, file.Id),
            csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.CompanyNotActive);
    }

    [Fact]
    public async Task Create_keeps_the_product_a_draft_and_opens_a_review_when_asked()
    {
        var (client, csrf, company, ownerId) = await S4TestSupport.VendorAsync(_host, "create-vendor@example.com");

        var phones = _host.SeedCategory($"phones-create-{Guid.NewGuid():N}"[..30], "Phones create");
        var file = _host.SeedOwnedFile(ownerId);

        var response = await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products",
            S4TestSupport.ProductBody(phones.Id, file.Id, nameEn: "Created phone", submitForReview: true),
            csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await S4TestSupport.ReadAsync<VendorProductDto>(response);

        body.Status.Should().Be("Draft");
        body.ReviewStatus.Should().Be("Pending");
        body.HasPendingReview.Should().BeTrue();

        var product = _host.Catalog.Products.Single(candidate => candidate.Id == body.Id);
        product.SubmittedByCompanyId.Should().Be(company.Id);
        product.PublishedAt.Should().BeNull();
    }

    [Fact]
    public async Task Create_writes_the_offer_and_its_opening_stock_with_the_product()
    {
        var (client, csrf, _, ownerId) = await S4TestSupport.VendorAsync(_host, "price-vendor@example.com");

        var phones = _host.SeedCategory($"phones-price-{Guid.NewGuid():N}"[..30], "Phones price");
        var file = _host.SeedOwnedFile(ownerId);

        var body = new
        {
            nameAr = "هاتف",
            nameEn = "Priced phone",
            shortDescriptionAr = "وصف",
            shortDescriptionEn = "Short",
            descriptionAr = "كامل",
            descriptionEn = "Full",
            categoryId = phones.Id,
            variants = new[]
            {
                new
                {
                    sku = "PRICED-1",
                    isDefault = true,
                    price = 100m,
                    initialQuantity = 5,
                },
            },
            media = new[] { new { fileAssetId = file.Id, isPrimary = true } },
        };

        var response = await S4TestSupport.PostAsync(client, "/api/v1/vendor/products", body, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        // S5: the price and the opening stock are kept as an offer, not rejected or dropped.
        var offer = _host.Offers.Offers.Should().ContainSingle().Subject;
        offer.Price.Should().Be(100m);
        offer.Status.Should().Be(SouqSmart.Domain.Enums.OfferStatus.Draft,
            "a new product is not published yet, so its offer stays a draft");
        offer.CompanyId.Should().NotBe(Guid.Empty);

        var inventory = _host.Offers.Inventories.Single(row => row.SellerOfferId == offer.Id);
        inventory.QuantityOnHand.Should().Be(5);
        _host.Offers.Transactions.Should().ContainSingle(entry => entry.InventoryId == inventory.Id);
    }

    [Fact]
    public async Task Create_refuses_a_hidden_category_and_a_sku_that_exists()
    {
        var (client, csrf, _, ownerId) = await S4TestSupport.VendorAsync(_host, "invalid-vendor@example.com");

        var seed = _host.SeedCatalog();
        var file = _host.SeedOwnedFile(ownerId);

        var hidden = await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products",
            S4TestSupport.ProductBody(seed.HiddenPhone, file.Id, sku: "HIDDEN-SKU"),
            csrf);
        hidden.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S4TestSupport.ErrorOf(hidden)).Code.Should().Be(ErrorCodes.ValidationError);

        (await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products",
            S4TestSupport.ProductBody(seed.Phones, file.Id, nameEn: "First dup", sku: "DUP-1"),
            csrf)).StatusCode.Should().Be(HttpStatusCode.Created);

        var duplicate = await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products",
            S4TestSupport.ProductBody(seed.Phones, file.Id, nameEn: "Dup", sku: "DUP-1"),
            csrf);
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(duplicate)).Code.Should().Be(ErrorCodes.SkuAlreadyExists);
    }

    [Fact]
    public async Task A_published_product_shared_edit_waits_for_review_and_leaves_the_live_row_unchanged()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "edit-vendor@example.com");

        var phones = _host.SeedCategory($"phones-edit-{Guid.NewGuid():N}"[..30], "Phones edit");
        var product = _host.SeedCompanyProduct(company.Id, phones.Id, "Live phone", "LIVE");

        var direct = await S2.CompanyTestSupport.PatchAsync(
            client, $"/api/v1/vendor/products/{product.Id}", new { nameEn = "Direct rename" }, csrf);

        direct.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(direct)).Code.Should().Be(ErrorCodes.ReviewRequired);

        var proposal = await S2.CompanyTestSupport.PatchAsync(
            client,
            $"/api/v1/vendor/products/{product.Id}",
            new { nameEn = "Proposed rename", submitForReview = true },
            csrf);

        proposal.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await S4TestSupport.ReadAsync<VendorProductDto>(proposal);

        body.ReviewStatus.Should().Be("Pending");
        product.NameEn.Should().Be("Live phone");

        // A second proposal while the first is pending would review a moving target.
        var second = await S2.CompanyTestSupport.PatchAsync(
            client,
            $"/api/v1/vendor/products/{product.Id}",
            new { nameEn = "Another rename", submitForReview = true },
            csrf);

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_draft_edit_applies_directly()
    {
        var (client, csrf, company, ownerId) = await S4TestSupport.VendorAsync(_host, "draft-vendor@example.com");

        var phones = _host.SeedCategory($"phones-draft-{Guid.NewGuid():N}"[..30], "Phones draft");
        var file = _host.SeedOwnedFile(ownerId);

        var created = await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products",
            S4TestSupport.ProductBody(phones.Id, file.Id, nameEn: "Draft phone", sku: "DRAFT-1"),
            csrf);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await S4TestSupport.ReadAsync<VendorProductDto>(created);

        var patch = await S2.CompanyTestSupport.PatchAsync(
            client,
            $"/api/v1/vendor/products/{body.Id}",
            new { nameEn = "Renamed draft" },
            csrf);

        patch.StatusCode.Should().Be(HttpStatusCode.OK);
        var product = _host.Catalog.Products.Single(candidate => candidate.Id == body.Id);
        product.NameEn.Should().Be("Renamed draft");
        _ = company;
    }
}
