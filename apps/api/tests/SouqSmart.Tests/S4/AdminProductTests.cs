using System.Net;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Governance;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Tests.S4;

/// <summary>The product review contract: approve, reject with a reason, and the snapshot hash guard.</summary>
public sealed class AdminProductTests : IClassFixture<S4TestHost>
{
    private readonly S4TestHost _host;

    public AdminProductTests(S4TestHost host) => _host = host;

    [Fact]
    public async Task Approve_publishes_the_product_and_the_public_read_finds_it()
    {
        var (vendor, vendorCsrf, _, ownerId) = await S4TestSupport.VendorAsync(_host, "approve-vendor@example.com");
        var (admin, adminCsrf) = await S4TestSupport.AdminAsync(_host, "approve-admin@example.com");

        var phones = _host.SeedCategory($"phones-approve-{Guid.NewGuid():N}"[..30], "Phones approve");
        var file = _host.SeedOwnedFile(ownerId);

        var created = await S4TestSupport.PostAsync(
            vendor,
            "/api/v1/vendor/products",
            S4TestSupport.ProductBody(phones.Id, file.Id, nameEn: "Approve me", sku: "APPROVE-1", submitForReview: true),
            vendorCsrf);

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var product = await S4TestSupport.ReadAsync<VendorProductDto>(created);
        var review = _host.Governance.Reviews.Single(candidate => candidate.ProductId == product.Id);

        var response = await S4TestSupport.PostAsync(
            admin,
            $"/api/v1/admin/products/{product.Id}/approve",
            new { reviewRequestId = review.Id, publishImmediately = true },
            adminCsrf);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var stored = _host.Catalog.Products.Single(candidate => candidate.Id == product.Id);
        stored.Status.Should().Be(ProductStatus.Published);
        stored.PublishedAt.Should().NotBeNull();
        review.Status.Should().Be(ProductReviewRequestStatus.Approved);

        var publicRead = await _host.CreateBrowser(withOrigin: false).GetAsync($"/api/v1/products/{product.Id}");
        publicRead.StatusCode.Should().Be(HttpStatusCode.OK);

        _ = ownerId;
    }

    [Fact]
    public async Task Approve_fails_with_409_when_the_product_changed_after_the_request()
    {
        var (vendor, vendorCsrf, _, ownerId) = await S4TestSupport.VendorAsync(_host, "drift-vendor@example.com");
        var (admin, adminCsrf) = await S4TestSupport.AdminAsync(_host, "drift-admin@example.com");

        var phones = _host.SeedCategory($"phones-drift-{Guid.NewGuid():N}"[..30], "Phones drift");
        var file = _host.SeedOwnedFile(ownerId);

        var created = await S4TestSupport.PostAsync(
            vendor,
            "/api/v1/vendor/products",
            S4TestSupport.ProductBody(phones.Id, file.Id, nameEn: "Drift phone", sku: "DRIFT-1", submitForReview: true),
            vendorCsrf);

        var product = await S4TestSupport.ReadAsync<VendorProductDto>(created);
        var review = _host.Governance.Reviews.Single(candidate => candidate.ProductId == product.Id);

        // The live row moves after the reviewer's snapshot was taken.
        _host.Catalog.Products.Single(candidate => candidate.Id == product.Id).ApplySharedFields(
            "اسم مختلف", "Changed after snapshot", "وصف قصير", "Short", "وصف", "Full",
            null, phones.Id, _host.Now);

        var response = await S4TestSupport.PostAsync(
            admin,
            $"/api/v1/admin/products/{product.Id}/approve",
            new { reviewRequestId = review.Id },
            adminCsrf);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.Conflict);
        review.Status.Should().Be(ProductReviewRequestStatus.Pending);
    }

    [Fact]
    public async Task Reject_stores_the_reason_notifies_the_vendor_and_creates_nothing()
    {
        var (vendor, vendorCsrf, _, ownerId) = await S4TestSupport.VendorAsync(_host, "reject-vendor@example.com");
        var (admin, adminCsrf) = await S4TestSupport.AdminAsync(_host, "reject-admin@example.com");

        var phones = _host.SeedCategory($"phones-reject-{Guid.NewGuid():N}"[..30], "Phones reject");
        var file = _host.SeedOwnedFile(ownerId);

        var created = await S4TestSupport.PostAsync(
            vendor,
            "/api/v1/vendor/products",
            S4TestSupport.ProductBody(phones.Id, file.Id, nameEn: "Reject me", sku: "REJECT-1", submitForReview: true),
            vendorCsrf);

        var product = await S4TestSupport.ReadAsync<VendorProductDto>(created);
        var review = _host.Governance.Reviews.Single(candidate => candidate.ProductId == product.Id);
        var notificationsBefore = _host.Governance.Notifications.Count;

        var response = await S4TestSupport.PostAsync(
            admin,
            $"/api/v1/admin/products/{product.Id}/reject",
            new
            {
                reviewRequestId = review.Id,
                reasonCode = "IncompleteContent",
                reasonAr = "الوصف غير مكتمل",
                reasonEn = "The description is incomplete",
                fieldPaths = new[] { "descriptionEn" },
            },
            adminCsrf);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await S4TestSupport.ReadAsync<AdminProductDto>(response);
        body.RejectionReason.Should().Be("The description is incomplete");

        review.Status.Should().Be(ProductReviewRequestStatus.Rejected);
        _host.Catalog.Products.Single(candidate => candidate.Id == product.Id).Status.Should().Be(ProductStatus.Draft);
        _host.Governance.Notifications.Count.Should().BeGreaterThan(notificationsBefore);

        // The rejection is a closed reason, not free text.
        var badReason = await S4TestSupport.PostAsync(
            admin,
            $"/api/v1/admin/products/{product.Id}/reject",
            new { reviewRequestId = review.Id, reasonCode = "Whatever", reasonAr = "x", reasonEn = "x" },
            adminCsrf);

        badReason.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task The_review_queue_is_reachable_only_with_the_admin_permission()
    {
        var (admin, _) = await S4TestSupport.AdminAsync(_host, "queue-admin@example.com");
        var (customer, _) = await S4TestSupport.CustomerAsync(_host, "queue-customer@example.com");
        var (vendor, _, _, _) = await S4TestSupport.VendorAsync(_host, "queue-vendor@example.com");

        (await admin.GetAsync("/api/v1/admin/products?awaitingReview=true")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await customer.GetAsync("/api/v1/admin/products")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await vendor.GetAsync("/api/v1/admin/products")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _host.CreateBrowser(withOrigin: false).GetAsync("/api/v1/admin/products"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Approving_without_a_matching_review_is_404()
    {
        var (admin, adminCsrf) = await S4TestSupport.AdminAsync(_host, "missing-admin@example.com");
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, "missing-vendor@example.com");

        var phones = _host.SeedCategory($"phones-missing-{Guid.NewGuid():N}"[..30], "Phones missing");
        var product = _host.SeedCompanyProduct(company.Id, phones.Id, "No review phone", "NOREVIEW");

        var response = await S4TestSupport.PostAsync(
            admin,
            $"/api/v1/admin/products/{product.Id}/approve",
            new { reviewRequestId = Guid.NewGuid() },
            adminCsrf);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
