using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// The PERSISTENCE AUDIT gate of part 4: every remaining state-changing route runs on the real
/// WebApplicationFactory against real PostgreSQL and the STATE CHANGE is read back with a fresh
/// DbContext. The response is never the evidence. Setup rows are seeded directly (a company in
/// review, a file asset the import references); the routes under test do the writing.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class OnboardingPersistenceTests(S11RealPostgresHost host)
{
    private readonly S11RealPostgresHost _host = host;
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    private async Task<TestActor> AdminAsync() => await _host.ActorAsync([RoleCodes.Admin]);

    private async Task<(TestActor Vendor, Guid CompanyId)> ApprovedVendorAsync()
    {
        var (vendor, companyId) = await _host.CompanyAsync();
        await using var db = _host.CreateContext();
        await db.Companies.Where(c => c.Id == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CompanyStatus.Approved).SetProperty(c => c.IsVerified, true));
        return (vendor, companyId);
    }

    private async Task<Guid> CategoryAsync()
    {
        await using var db = _host.CreateContext();
        var tag = Guid.NewGuid().ToString("N");
        var category = Category.Create(null, $"onb-cat-{tag}"[..30], "تصنيف", $"Category {tag[..8]}", null, null, null, 0, Now);
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return category.Id;
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode expected, string because)
    {
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, "{0}: {1}", because, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<Guid> CompanyInReviewAsync()
    {
        var (_, companyId) = await _host.CompanyAsync();
        await using var db = _host.CreateContext();
        await db.Companies.Where(c => c.Id == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CompanyStatus.PendingReview));
        // The approval requires the two mandatory documents to be usable; the upload route
        // answers 503 (OD-25), so the file rows and the document rows are seeded here.
        foreach (var type in Company.RequiredDocuments)
        {
            var file = FileAsset.Declare(Guid.NewGuid(), "CompanyDocument", "doc.pdf", "application/pdf", 1024, Now);
            file.MarkUploaded($"onb/doc/{file.Id:N}", Now);
            db.FileAssets.Add(file);
            db.CompanyDocuments.Add(CompanyDocument.Submit(companyId, file.Id, type, Now));
        }

        await db.SaveChangesAsync();
        return companyId;
    }

    [Fact]
    public async Task Admin_company_approval_is_stored_with_the_notification()
    {
        var companyId = await CompanyInReviewAsync();
        var admin = await AdminAsync();
        await JsonAsync(await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/companies/{companyId}/approve",
            new { note = "Looks good" }), HttpStatusCode.OK, "company approve");

        await using var db = _host.CreateContext();
        var stored = await db.Companies.AsNoTracking().SingleAsync(c => c.Id == companyId);
        stored.Status.Should().Be(CompanyStatus.Approved);
        stored.ApprovedAt.Should().NotBeNull();
        (await db.Notifications.AsNoTracking().CountAsync(n => n.Type == "CompanyApproved")).Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Admin_company_rejection_is_stored_and_the_company_is_not_approved()
    {
        var companyId = await CompanyInReviewAsync();
        var admin = await AdminAsync();
        await JsonAsync(await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/companies/{companyId}/reject",
            new { reasonCode = "Duplicate", reasonAr = "شركة مكررة", reasonEn = "Duplicate company" }),
            HttpStatusCode.OK, "company reject");

        await using var db = _host.CreateContext();
        var stored = await db.Companies.AsNoTracking().SingleAsync(c => c.Id == companyId);
        stored.Status.Should().Be(CompanyStatus.Rejected);
        stored.ApprovedAt.Should().BeNull();
        stored.RejectionReasonCode.Should().Be(CompanyRejectionReason.Duplicate);
    }

    [Fact]
    public async Task Vendor_brand_request_and_admin_approval_persist_the_request_and_the_brand()
    {
        var (vendor, _) = await ApprovedVendorAsync();
        var admin = await AdminAsync();
        var tag = Guid.NewGuid().ToString("N");
        var nameEn = $"Onboard brand {tag[..8]}";
        var created = await S11Http.SendAsync(vendor.Client, HttpMethod.Post, "/api/v1/vendor/brand-requests",
            new { nameAr = $"ماركة {tag[..8]}", nameEn });
        var body = await JsonAsync(created, HttpStatusCode.Created, "brand request create");
        var requestId = body.GetProperty("id").GetGuid();

        await using (var db = _host.CreateContext())
        {
            (await db.BrandRequests.AsNoTracking().SingleAsync(r => r.Id == requestId)).Status.Should().Be(BrandRequestStatus.Pending);
        }

        await JsonAsync(await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/brand-requests/{requestId}/approve",
            new { }), HttpStatusCode.OK, "brand request approve");

        await using (var db = _host.CreateContext())
        {
            var stored = await db.BrandRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
            stored.Status.Should().Be(BrandRequestStatus.Approved);
            stored.CreatedBrandId.Should().NotBeNull();
            (await db.Brands.AsNoTracking().AnyAsync(b => b.Id == stored.CreatedBrandId!.Value && b.NameEn == nameEn))
                .Should().BeTrue("the approval creates the brand row");
        }
    }

    [Fact]
    public async Task Admin_brand_request_rejection_is_stored_and_creates_no_brand()
    {
        var (vendor, _) = await ApprovedVendorAsync();
        var admin = await AdminAsync();
        var tag = Guid.NewGuid().ToString("N");
        var nameEn = $"Rejected brand {tag[..8]}";
        var created = await S11Http.SendAsync(vendor.Client, HttpMethod.Post, "/api/v1/vendor/brand-requests",
            new { nameAr = $"ماركة {tag[..8]}", nameEn });
        var requestId = (await JsonAsync(created, HttpStatusCode.Created, "brand request create")).GetProperty("id").GetGuid();

        await JsonAsync(await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/brand-requests/{requestId}/reject",
            new { reason = "Already covered by an existing brand" }), HttpStatusCode.OK, "brand request reject");

        await using var db = _host.CreateContext();
        var stored = await db.BrandRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        stored.Status.Should().Be(BrandRequestStatus.Rejected);
        stored.CreatedBrandId.Should().BeNull();
        (await db.Brands.AsNoTracking().AnyAsync(b => b.NameEn == nameEn)).Should().BeFalse();
    }

    [Fact]
    public async Task Vendor_category_request_and_admin_approval_persist_the_request_and_the_category()
    {
        var (vendor, _) = await ApprovedVendorAsync();
        var admin = await AdminAsync();
        var tag = Guid.NewGuid().ToString("N");
        var nameEn = $"Onboard category {tag[..8]}";
        var created = await S11Http.SendAsync(vendor.Client, HttpMethod.Post, "/api/v1/vendor/category-requests",
            new { nameAr = $"تصنيف {tag[..8]}", nameEn, parentCategoryId = (Guid?)null });
        var requestId = (await JsonAsync(created, HttpStatusCode.Created, "category request create")).GetProperty("id").GetGuid();

        await JsonAsync(await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/category-requests/{requestId}/approve",
            new { }), HttpStatusCode.OK, "category request approve");

        await using var db = _host.CreateContext();
        var stored = await db.CategoryRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        stored.Status.Should().Be(CategoryRequestStatus.Approved);
        stored.CreatedCategoryId.Should().NotBeNull();
        (await db.Categories.AsNoTracking().AnyAsync(c => c.Id == stored.CreatedCategoryId!.Value && c.NameEn == nameEn))
            .Should().BeTrue("the approval creates the category row");
    }

    [Fact]
    public async Task Admin_category_request_rejection_is_stored_and_creates_no_category()
    {
        var (vendor, _) = await ApprovedVendorAsync();
        var admin = await AdminAsync();
        var tag = Guid.NewGuid().ToString("N");
        var nameEn = $"Rejected category {tag[..8]}";
        var created = await S11Http.SendAsync(vendor.Client, HttpMethod.Post, "/api/v1/vendor/category-requests",
            new { nameAr = $"تصنيف {tag[..8]}", nameEn, parentCategoryId = (Guid?)null });
        var requestId = (await JsonAsync(created, HttpStatusCode.Created, "category request create")).GetProperty("id").GetGuid();

        await JsonAsync(await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/category-requests/{requestId}/reject",
            new { reason = "Not enough demand" }), HttpStatusCode.OK, "category request reject");

        await using var db = _host.CreateContext();
        var stored = await db.CategoryRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        stored.Status.Should().Be(CategoryRequestStatus.Rejected);
        stored.CreatedCategoryId.Should().BeNull();
        (await db.Categories.AsNoTracking().AnyAsync(c => c.NameEn == nameEn)).Should().BeFalse();
    }

    [Fact]
    public async Task Import_preview_persists_the_job_and_confirm_persists_the_products_once()
    {
        var (vendor, companyId) = await ApprovedVendorAsync();
        var categoryId = await CategoryAsync();
        Guid fileId;
        await using (var db = _host.CreateContext())
        {
            var file = FileAsset.Declare(vendor.UserId, "ProductImport", "rows.csv", "text/csv", 2048, Now);
            file.MarkUploaded($"onb/{file.Id:N}", Now);
            db.FileAssets.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
        }

        object Row(int row, string nameEn, string sku) => new
        {
            row,
            nameAr = $"{nameEn} عربي",
            nameEn,
            shortDescriptionAr = "وصف قصير",
            shortDescriptionEn = "Short description",
            descriptionAr = "وصف كامل",
            descriptionEn = "Full description",
            brandId = (Guid?)null,
            categoryId,
            sku,
            barcode = (string?)null,
            attributes = new Dictionary<string, string>(),
        };

        var tag = Guid.NewGuid().ToString("N")[..8];
        var preview = await S11Http.SendAsync(vendor.Client, HttpMethod.Post, "/api/v1/vendor/products/import/preview",
            new { fileAssetId = fileId, format = "Csv", rows = new[] { Row(1, $"Import one {tag}", $"IMP1-{tag}"), Row(2, $"Import two {tag}", $"IMP2-{tag}") } });
        var previewBody = await JsonAsync(preview, HttpStatusCode.OK, "import preview");
        var jobId = previewBody.GetProperty("jobId").GetGuid();

        await using (var db = _host.CreateContext())
        {
            var job = await db.ProductImportJobs.AsNoTracking().SingleAsync(j => j.Id == jobId);
            job.CompanyId.Should().Be(companyId);
            job.Status.Should().Be(ImportJobStatus.PreviewReady);
            (await db.Products.AsNoTracking().CountAsync(p => p.NameEn.StartsWith("Import ") && p.SubmittedByCompanyId == companyId))
                .Should().Be(0, "a preview never writes a product");
        }

        var confirm = await S11Http.SendAsync(vendor.Client, HttpMethod.Post, "/api/v1/vendor/products/import/confirm",
            new { jobId, submitForReview = true });
        await JsonAsync(confirm, HttpStatusCode.Accepted, "import confirm");

        await using (var db = _host.CreateContext())
        {
            (await db.Products.AsNoTracking().CountAsync(p => p.SubmittedByCompanyId == companyId
                && (p.NameEn == $"Import one {tag}" || p.NameEn == $"Import two {tag}")))
                .Should().Be(2, "confirm stores both rows");
            (await db.ProductImportJobs.AsNoTracking().SingleAsync(j => j.Id == jobId)).Status
                .Should().Be(ImportJobStatus.Confirmed);
        }

        // A second confirm is a no-op: no extra product rows.
        await JsonAsync(await S11Http.SendAsync(vendor.Client, HttpMethod.Post, "/api/v1/vendor/products/import/confirm",
            new { jobId, submitForReview = true }), HttpStatusCode.Accepted, "second import confirm");
        await using (var db = _host.CreateContext())
        {
            (await db.Products.AsNoTracking().CountAsync(p => p.SubmittedByCompanyId == companyId
                && (p.NameEn == $"Import one {tag}" || p.NameEn == $"Import two {tag}")))
                .Should().Be(2, "the second confirm does not import the rows again");
        }
    }

    [Fact]
    public async Task Vendor_submit_for_review_of_a_draft_stores_the_fields_and_a_matching_review()
    {
        var (vendor, companyId) = await ApprovedVendorAsync();
        var categoryId = await CategoryAsync();
        Guid productId;
        await using (var db = _host.CreateContext())
        {
            var tag = Guid.NewGuid().ToString("N");
            var product = Product.Create($"onb-prod-{tag}"[..40], "منتج", "Original name", "وصف قصير", "Short",
                "وصف كامل", "Full description", null, categoryId, companyId, Now);
            db.Products.Add(product);
            db.ProductVariants.Add(ProductVariant.Create(product.Id, $"ONB-{tag}"[..20], "افتراضي", "Default",
                null, null, null, null, null, null, true, Now));
            await db.SaveChangesAsync();
            productId = product.Id;
        }

        await JsonAsync(await S11Http.SendAsync(vendor.Client, HttpMethod.Patch, $"/api/v1/vendor/products/{productId}",
            new { nameEn = "Submitted name", submitForReview = true }), HttpStatusCode.OK, "submit for review");

        await using var check = _host.CreateContext();
        // A draft is the vendor's workspace (INV-15): the submitted content is the live row and the
        // review snapshot equals it, so the admin approval compares two identical hashes.
        var live = await check.Products.AsNoTracking().SingleAsync(p => p.Id == productId);
        live.NameEn.Should().Be("Submitted name", "a draft edit is the draft itself");
        var review = await check.ProductReviewRequests.AsNoTracking().SingleAsync(r => r.ProductId == productId);
        review.Status.Should().Be(ProductReviewRequestStatus.Pending);
        review.Revision.Should().Be(1);
        review.Snapshot.Should().Contain("Submitted name");
    }

    [Fact]
    public async Task Two_factor_enrolment_is_stored_and_the_setup_sessions_are_revoked()
    {
        var admin = await AdminAsync();
        var setup = await S11Http.SendAsync(admin.Client, HttpMethod.Post, "/api/v1/auth/2fa/setup", new { });
        var material = await JsonAsync(setup, HttpStatusCode.OK, "2fa setup");
        var secret = material.GetProperty("secret").GetString()!;
        var code = S1.S1TestHost.TotpCode(secret, DateTimeOffset.UtcNow);

        await JsonAsync(await S11Http.SendAsync(admin.Client, HttpMethod.Post, "/api/v1/auth/2fa/enable", new { code }),
            HttpStatusCode.OK, "2fa enable");

        await using var db = _host.CreateContext();
        var stored = await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == admin.UserId);
        stored.TwoFactorEnabled.Should().BeTrue();
        stored.TwoFactorSecretEncrypted.Should().NotBeNull();
        (await db.TwoFactorRecoveryCodes.AsNoTracking().CountAsync(c => c.UserId == admin.UserId))
            .Should().BeGreaterThan(0, "the recovery codes are stored hashed");
        var sessions = await db.Sessions.AsNoTracking().Where(s => s.UserId == admin.UserId).ToArrayAsync();
        sessions.Should().NotBeEmpty();
        sessions.Should().OnlyContain(s => s.RevokedAt != null, "every setup session ends at enrolment");
    }
}
