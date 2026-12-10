using System.Net;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Governance;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Tests.S4;

/// <summary>
/// PA-15…PA-20: a vendor requests, an admin decides, and only an approval creates the brand or
/// category. A repeated pending request is the same request, not a second row.
/// </summary>
public sealed class BrandCategoryRequestTests : IClassFixture<S4TestHost>
{
    private readonly S4TestHost _host;

    public BrandCategoryRequestTests(S4TestHost host) => _host = host;

    [Fact]
    public async Task A_repeated_pending_brand_request_returns_the_same_row()
    {
        var (vendor, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "brand-request@example.com");

        var first = await S4TestSupport.PostAsync(
            vendor,
            "/api/v1/vendor/brand-requests",
            new { nameAr = "علامة", nameEn = "Requested brand", note = "please" },
            csrf);

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await S4TestSupport.ReadAsync<BrandRequestDto>(first);
        created.Status.Should().Be("Pending");
        created.CompanyId.Should().Be(company.Id);

        var second = await S4TestSupport.PostAsync(
            vendor,
            "/api/v1/vendor/brand-requests",
            new { nameAr = "علامة", nameEn = "Requested brand" },
            csrf);

        second.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S4TestSupport.ReadAsync<BrandRequestDto>(second)).Id.Should().Be(created.Id);
        _host.Governance.BrandRequests.Count(request => request.RequestedByCompanyId == company.Id)
            .Should().Be(1);
    }

    [Fact]
    public async Task Approving_a_brand_request_creates_the_brand_and_a_second_decision_is_409()
    {
        var (vendor, csrf, _, _) = await S4TestSupport.VendorAsync(_host, "brand-approve@example.com");
        var (admin, adminCsrf) = await S4TestSupport.AdminAsync(_host, "brand-admin@example.com");

        var create = await S4TestSupport.PostAsync(
            vendor,
            "/api/v1/vendor/brand-requests",
            new { nameAr = "ماركة جديدة", nameEn = "Fresh brand" },
            csrf);

        var request = await S4TestSupport.ReadAsync<BrandRequestDto>(create);

        var queue = await admin.GetAsync("/api/v1/admin/brand-requests?status=Pending");
        queue.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S4TestSupport.ReadAsync<PaginatedResponse<BrandRequestDto>>(queue)).Data
            .Should().Contain(item => item.Id == request.Id);

        var approve = await S4TestSupport.PostAsync(
            admin,
            $"/api/v1/admin/brand-requests/{request.Id}/approve",
            new { },
            adminCsrf);

        approve.StatusCode.Should().Be(HttpStatusCode.OK);
        var decided = await S4TestSupport.ReadAsync<BrandRequestDto>(approve);
        decided.Status.Should().Be("Approved");
        decided.CreatedBrandId.Should().NotBeNull();
        _host.Catalog.Brands.Should().Contain(brand => brand.NameEn == "Fresh brand");

        var again = await S4TestSupport.PostAsync(
            admin,
            $"/api/v1/admin/brand-requests/{request.Id}/approve",
            new { },
            adminCsrf);

        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Rejecting_a_brand_request_requires_a_reason_and_creates_no_brand()
    {
        var (vendor, csrf, _, _) = await S4TestSupport.VendorAsync(_host, "brand-reject@example.com");
        var (admin, adminCsrf) = await S4TestSupport.AdminAsync(_host, "brand-reject-admin@example.com");

        var create = await S4TestSupport.PostAsync(
            vendor,
            "/api/v1/vendor/brand-requests",
            new { nameAr = "مرفوض", nameEn = "Rejected brand" },
            csrf);

        var request = await S4TestSupport.ReadAsync<BrandRequestDto>(create);

        var noReason = await S4TestSupport.PostAsync(
            admin, $"/api/v1/admin/brand-requests/{request.Id}/reject", new { reason = "" }, adminCsrf);
        noReason.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var reject = await S4TestSupport.PostAsync(
            admin,
            $"/api/v1/admin/brand-requests/{request.Id}/reject",
            new { reason = "Already covered by an existing brand" },
            adminCsrf);

        reject.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S4TestSupport.ReadAsync<BrandRequestDto>(reject)).Status.Should().Be("Rejected");
        _host.Catalog.Brands.Should().NotContain(brand => brand.NameEn == "Rejected brand");
    }

    [Fact]
    public async Task A_category_request_beyond_the_fourth_level_is_refused_and_approval_creates_the_category()
    {
        var (vendor, csrf, _, _) = await S4TestSupport.VendorAsync(_host, "category-request@example.com");
        var (admin, adminCsrf) = await S4TestSupport.AdminAsync(_host, "category-admin@example.com");

        var level1 = _host.SeedCategory($"l1-{Guid.NewGuid():N}"[..24], "Level one");
        var level2 = _host.SeedCategory($"l2-{Guid.NewGuid():N}"[..24], "Level two", level1.Id);
        var level3 = _host.SeedCategory($"l3-{Guid.NewGuid():N}"[..24], "Level three", level2.Id);
        var level4 = _host.SeedCategory($"l4-{Guid.NewGuid():N}"[..24], "Level four", level3.Id);

        var tooDeep = await S4TestSupport.PostAsync(
            vendor,
            "/api/v1/vendor/category-requests",
            new { nameAr = "خامس", nameEn = "Level five", parentCategoryId = level4.Id },
            csrf);

        tooDeep.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S4TestSupport.ErrorOf(tooDeep)).Code.Should().Be(ErrorCodes.ValidationError);

        var create = await S4TestSupport.PostAsync(
            vendor,
            "/api/v1/vendor/category-requests",
            new { nameAr = "جديد", nameEn = "Requested category", parentCategoryId = level3.Id },
            csrf);

        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var request = await S4TestSupport.ReadAsync<CategoryRequestDto>(create);
        request.Status.Should().Be("Pending");

        var approve = await S4TestSupport.PostAsync(
            admin, $"/api/v1/admin/category-requests/{request.Id}/approve", new { }, adminCsrf);

        approve.StatusCode.Should().Be(HttpStatusCode.OK);
        var decided = await S4TestSupport.ReadAsync<CategoryRequestDto>(approve);
        decided.CreatedCategoryId.Should().NotBeNull();

        var category = _host.Catalog.Categories.Single(candidate => candidate.Id == decided.CreatedCategoryId);
        category.ParentId.Should().Be(level3.Id);
        category.NameEn.Should().Be("Requested category");
    }

    [Fact]
    public async Task The_request_queues_are_admin_only_and_reject_a_customer_context()
    {
        var (customer, customerCsrf) = await S4TestSupport.CustomerAsync(_host, "queue-customer-req@example.com");

        (await customer.GetAsync("/api/v1/admin/brand-requests")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.GetAsync("/api/v1/admin/category-requests")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S4TestSupport.PostAsync(customer, $"/api/v1/vendor/brand-requests", new
        {
            nameAr = "x",
            nameEn = "customer brand",
        }, customerCsrf)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_brand_that_already_exists_is_a_duplicate_and_never_a_request()
    {
        var (vendor, csrf, _, _) = await S4TestSupport.VendorAsync(_host, "brand-dup@example.com");
        _host.SeedBrand($"existing-{Guid.NewGuid():N}"[..24], "Existing brand");

        var response = await S4TestSupport.PostAsync(
            vendor,
            "/api/v1/vendor/brand-requests",
            new { nameAr = "موجودة", nameEn = "Existing brand" },
            csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.DuplicateBrand);
        _ = CompanyMembershipRole.Owner;
    }
}
