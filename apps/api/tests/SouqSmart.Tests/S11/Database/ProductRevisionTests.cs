using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// The vendor product review flow after a rejection and for a published product. Onboarding smoke
/// part 4 found that a rejected product could be edited and "resubmitted" but the admin approval
/// answered 409 CONFLICT because the approval compares the live row with the review snapshot.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class ProductRevisionTests(S11RealPostgresHost host)
{
    private readonly S11RealPostgresHost _host = host;
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    private async Task<(TestActor Vendor, TestActor Admin, Guid CompanyId, Guid CategoryId)> SetupAsync()
    {
        var (vendor, companyId) = await _host.CompanyAsync();
        var admin = await _host.ActorAsync([RoleCodes.Admin]);
        await using var db = _host.CreateContext();
        await db.Companies.Where(c => c.Id == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CompanyStatus.Approved).SetProperty(c => c.IsVerified, true));
        var tag = Guid.NewGuid().ToString("N");
        var category = Category.Create(null, $"rev-cat-{tag}"[..30], "تصنيف", $"Category {tag[..8]}", null, null, null, 0, Now);
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return (vendor, admin, companyId, category.Id);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode expected, string because)
    {
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, "{0}: {1}", because, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<Guid> ProductInReviewAsync(TestActor vendor, Guid categoryId)
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        Guid mediaId;
        await using (var db = _host.CreateContext())
        {
            var media = FileAsset.Declare(vendor.UserId, "ProductMedia", "main.jpg", "image/jpeg", 2048, Now);
            media.MarkUploaded($"rev/{media.Id:N}", Now);
            db.FileAssets.Add(media);
            await db.SaveChangesAsync();
            mediaId = media.Id;
        }

        var created = await S11Http.SendAsync(vendor.Client, HttpMethod.Post, "/api/v1/vendor/products", new
        {
            nameAr = $"منتج {tag}",
            nameEn = $"Revision product {tag}",
            shortDescriptionAr = "وصف قصير",
            shortDescriptionEn = "Short",
            descriptionAr = "وصف كامل",
            descriptionEn = "Full description",
            brandId = (Guid?)null,
            categoryId,
            variants = new[] { new { sku = $"REV-{tag}", nameAr = "افتراضي", nameEn = "Default", isDefault = true, price = 20m, initialQuantity = 2 } },
            media = new[] { new { fileAssetId = mediaId, altAr = "صورة", altEn = "Image", isPrimary = true } },
            submitForReview = true,
        });
        var body = await JsonAsync(created, HttpStatusCode.Created, "product create");
        return body.GetProperty("id").GetGuid();
    }

    private async Task<Guid> PendingReviewAsync(Guid productId)
    {
        await using var db = _host.CreateContext();
        return await db.ProductReviewRequests.AsNoTracking()
            .Where(r => r.ProductId == productId && r.Status == ProductReviewRequestStatus.Pending)
            .OrderByDescending(r => r.Revision).Select(r => r.Id).FirstAsync();
    }

    [Fact]
    public async Task Rejected_product_is_edited_resubmitted_and_approved_then_published()
    {
        var (vendor, admin, _, categoryId) = await SetupAsync();
        var productId = await ProductInReviewAsync(vendor, categoryId);
        var firstReview = await PendingReviewAsync(productId);

        await JsonAsync(await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/products/{productId}/reject", new
        {
            reviewRequestId = firstReview, reasonCode = "IncompleteContent", reasonAr = "الوصف غير مكتمل", reasonEn = "Incomplete",
        }), HttpStatusCode.OK, "reject the draft");

        // A draft is the vendor's workspace: the edit is applied directly (INV-15).
        await JsonAsync(await S11Http.SendAsync(vendor.Client, HttpMethod.Patch, $"/api/v1/vendor/products/{productId}",
            new { nameEn = "Edited after rejection" }), HttpStatusCode.OK, "edit the rejected draft");
        await using (var db = _host.CreateContext())
        {
            (await db.Products.AsNoTracking().SingleAsync(p => p.Id == productId)).NameEn.Should().Be("Edited after rejection");
        }

        // Then the resubmission asks for review without further changes; a review must still be opened.
        await JsonAsync(await S11Http.SendAsync(vendor.Client, HttpMethod.Patch, $"/api/v1/vendor/products/{productId}",
            new { submitForReview = true }), HttpStatusCode.OK, "resubmit for review");

        await using (var db = _host.CreateContext())
        {
            var pending = await db.ProductReviewRequests.AsNoTracking()
                .SingleOrDefaultAsync(r => r.ProductId == productId && r.Status == ProductReviewRequestStatus.Pending);
            pending.Should().NotBeNull("a resubmission opens a new review even when no field changed in that request");
            pending!.Revision.Should().Be(2);
            pending.Snapshot.Should().Contain("Edited after rejection");
        }

        var secondReview = await PendingReviewAsync(productId);
        await JsonAsync(await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/products/{productId}/approve",
            new { reviewRequestId = secondReview, publishImmediately = true }), HttpStatusCode.OK, "approve the resubmission");

        await using (var db = _host.CreateContext())
        {
            var product = await db.Products.AsNoTracking().SingleAsync(p => p.Id == productId);
            product.Status.Should().Be(ProductStatus.Published);
            product.NameEn.Should().Be("Edited after rejection");
            (await db.ProductReviewRequests.AsNoTracking().SingleAsync(r => r.Id == secondReview)).Status
                .Should().Be(ProductReviewRequestStatus.Approved);
        }
    }

    [Fact]
    public async Task Published_product_revision_is_submitted_and_approved_and_applies_the_snapshot()
    {
        var (vendor, admin, _, categoryId) = await SetupAsync();
        var productId = await ProductInReviewAsync(vendor, categoryId);
        var firstReview = await PendingReviewAsync(productId);
        await JsonAsync(await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/products/{productId}/approve",
            new { reviewRequestId = firstReview, publishImmediately = true }), HttpStatusCode.OK, "publish the product");

        await JsonAsync(await S11Http.SendAsync(vendor.Client, HttpMethod.Patch, $"/api/v1/vendor/products/{productId}",
            new { nameEn = "Published revision name", submitForReview = true }), HttpStatusCode.OK, "submit a revision");

        await using (var db = _host.CreateContext())
        {
            var live = await db.Products.AsNoTracking().SingleAsync(p => p.Id == productId);
            live.NameEn.Should().NotBe("Published revision name", "the live published row does not change before approval");
            live.Status.Should().Be(ProductStatus.Published);
        }

        var revision = await PendingReviewAsync(productId);
        await using (var db = _host.CreateContext())
        {
            (await db.ProductReviewRequests.AsNoTracking().SingleAsync(r => r.Id == revision)).Status
                .Should().Be(ProductReviewRequestStatus.Pending, "the submitted revision is pending");
        }

        await JsonAsync(await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/products/{productId}/approve",
            new { reviewRequestId = revision }), HttpStatusCode.OK, "approve the revision");

        await using (var db = _host.CreateContext())
        {
            var product = await db.Products.AsNoTracking().SingleAsync(p => p.Id == productId);
            product.NameEn.Should().Be("Published revision name");
            product.Status.Should().Be(ProductStatus.Published);
        }
    }
}
