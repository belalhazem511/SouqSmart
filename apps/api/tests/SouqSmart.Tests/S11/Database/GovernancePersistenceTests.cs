using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Features.Catalog.Governance;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// The persistence defect class the real-API smoke found: a store that returns an untracked row for a
/// write path. Every route below mutates a row that the governance store loaded, so the test asserts the
/// stored row with a fresh DbContext (the response is not evidence). The negative cases prove the fix does
/// not leak an unintended change: a reject, a cancel and a failed approval leave the live row unchanged.
/// Real HTTP against the real disposable local PostgreSQL.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class GovernancePersistenceTests(S11RealPostgresHost host)
{
    private readonly S11RealPostgresHost _host = host;

    private sealed record Seeded(Guid ProductId, Guid ReviewId, Guid CompanyId, Guid CategoryId, string NameEn);

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);

    private async Task<Seeded> DraftProductWithReviewAsync()
    {
        var (_, companyId) = await _host.CompanyAsync();
        var admin = await _host.ActorAsync([RoleCodes.Admin]);
        await using var db = _host.CreateContext();
        var tag = Guid.NewGuid().ToString("N");
        var category = Category.Create(null, $"gov-cat-{tag}"[..30], "تصنيف", "Category", null, null, null, 0, Now);
        db.Categories.Add(category);
        var name = $"Governance product {tag[..8]}";
        var product = Product.Create($"gov-prod-{tag}"[..40], "منتج", name, "وصف قصير", "Short description",
            "وصف كامل", "Full description", null, category.Id, companyId, Now);
        db.Products.Add(product);
        var variant = ProductVariant.Create(product.Id, $"GOV-{tag}"[..20], "افتراضي", "Default",
            null, null, null, null, null, null, true, Now);
        db.ProductVariants.Add(variant);
        // A primary image is required to publish (INV-10); the approval route must see a complete product.
        var file = FileAsset.Declare(admin.UserId, "ProductImage", $"gov-{tag}.png", "image/png", 1024, Now);
        file.MarkUploaded($"gov/{tag}.png", Now);
        db.FileAssets.Add(file);
        db.ProductMedia.Add(ProductMedia.Create(product.Id, file.Id, ProductMediaType.Image, 0, null, null, true, Now));
        var snapshot = ProductReviewSnapshot.Of(product);
        var review = ProductReviewRequest.Submit(product.Id, admin.UserId, companyId, 1, snapshot.ToJson(), snapshot.Hash(), Now);
        db.ProductReviewRequests.Add(review);
        await db.SaveChangesAsync();
        return new Seeded(product.Id, review.Id, companyId, category.Id, name);
    }

    private async Task<JsonElement> PostAsync(TestActor admin, string url, object body)
    {
        var response = await S11Http.SendAsync(admin.Client, HttpMethod.Post, url, body);
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, "{0}: {1}", url, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    [Fact]
    public async Task Admin_approval_publishes_the_product_in_postgresql_not_only_in_the_response()
    {
        var seeded = await DraftProductWithReviewAsync();
        var admin = await _host.ActorAsync([RoleCodes.Admin]);
        await PostAsync(admin, $"/api/v1/admin/products/{seeded.ProductId}/approve",
            new { reviewRequestId = seeded.ReviewId, publishImmediately = true });

        await using var db = _host.CreateContext();
        var stored = await db.Products.AsNoTracking().SingleAsync(p => p.Id == seeded.ProductId);
        stored.Status.Should().Be(ProductStatus.Published);
        stored.PublishedAt.Should().NotBeNull();
        (await db.ProductReviewRequests.AsNoTracking().SingleAsync(r => r.Id == seeded.ReviewId))
            .Status.Should().Be(ProductReviewRequestStatus.Approved);
    }

    [Fact]
    public async Task Admin_rejection_changes_the_review_only_and_leaves_the_product_unchanged()
    {
        var seeded = await DraftProductWithReviewAsync();
        var admin = await _host.ActorAsync([RoleCodes.Admin]);
        await PostAsync(admin, $"/api/v1/admin/products/{seeded.ProductId}/reject", new
        {
            reviewRequestId = seeded.ReviewId,
            reasonCode = "IncompleteContent",
            reasonAr = "الوصف غير مكتمل",
            reasonEn = "The description is incomplete",
            fieldPaths = new[] { "descriptionEn" },
        });

        await using var db = _host.CreateContext();
        var stored = await db.Products.AsNoTracking().SingleAsync(p => p.Id == seeded.ProductId);
        stored.Status.Should().Be(ProductStatus.Draft);
        stored.PublishedAt.Should().BeNull();
        stored.NameEn.Should().Be(seeded.NameEn, "a rejection never edits the live shared fields");
        (await db.ProductReviewRequests.AsNoTracking().SingleAsync(r => r.Id == seeded.ReviewId))
            .Status.Should().Be(ProductReviewRequestStatus.Rejected);
        (await db.Notifications.AsNoTracking().CountAsync(n => n.Type == "ProductRejected"))
            .Should().BeGreaterThan(0, "the rejection writes the owner notification");
    }

    [Fact]
    public async Task An_approval_with_a_drifted_product_is_409_and_writes_nothing()
    {
        var seeded = await DraftProductWithReviewAsync();
        await using (var db = _host.CreateContext())
        {
            var live = await db.Products.SingleAsync(p => p.Id == seeded.ProductId);
            live.ApplySharedFields("منتج", "Changed after the snapshot", "وصف قصير", "Short description",
                "وصف كامل", "Full description", null, seeded.CategoryId, Now);
            await db.SaveChangesAsync();
        }

        var admin = await _host.ActorAsync([RoleCodes.Admin]);
        var response = await S11Http.SendAsync(admin.Client, HttpMethod.Post,
            $"/api/v1/admin/products/{seeded.ProductId}/approve", new { reviewRequestId = seeded.ReviewId });
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(response)).Should().Be("CONFLICT");

        await using var check = _host.CreateContext();
        var stored = await check.Products.AsNoTracking().SingleAsync(p => p.Id == seeded.ProductId);
        stored.Status.Should().Be(ProductStatus.Draft);
        stored.PublishedAt.Should().BeNull();
        stored.NameEn.Should().Be("Changed after the snapshot", "only the explicit, saved edit is stored");
        (await check.ProductReviewRequests.AsNoTracking().SingleAsync(r => r.Id == seeded.ReviewId))
            .Status.Should().Be(ProductReviewRequestStatus.Pending);
    }

    [Fact]
    public async Task A_vendor_edit_of_a_draft_product_is_stored_in_postgresql()
    {
        // The same defect class: the vendor update handler edits the row returned by
        // FindVendorProductAsync and relies on SaveChangesAsync to persist it.
        var (vendor, companyId) = await _host.CompanyAsync();
        var admin = await _host.ActorAsync([RoleCodes.Admin]);
        Guid productId;
        await using (var db = _host.CreateContext())
        {
            // The approval route of S2 needs a complete profile; the vendor gate only reads the status,
            // so the seeded company is approved directly (this test is about the product write path).
            await db.Companies.Where(c => c.Id == companyId)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CompanyStatus.Approved));

            var tag = Guid.NewGuid().ToString("N");
            var category = Category.Create(null, $"vendor-cat-{tag}"[..30], "تصنيف", "Category", null, null, null, 0, Now);
            db.Categories.Add(category);
            var product = Product.Create($"vendor-prod-{tag}"[..40], "منتج", "Original vendor name", "وصف قصير", "Short",
                "وصف كامل", "Full description", null, category.Id, companyId, Now);
            db.Products.Add(product);
            db.ProductVariants.Add(ProductVariant.Create(product.Id, $"VEN-{tag}"[..20], "افتراضي", "Default",
                null, null, null, null, null, null, true, Now));
            await db.SaveChangesAsync();
            productId = product.Id;
        }

        var response = await S11Http.SendAsync(vendor.Client, HttpMethod.Patch, $"/api/v1/vendor/products/{productId}",
            new { nameEn = "Vendor edit persisted" });
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);

        await using var check = _host.CreateContext();
        var stored = await check.Products.AsNoTracking().SingleAsync(p => p.Id == productId);
        stored.NameEn.Should().Be("Vendor edit persisted", "the vendor edit must reach PostgreSQL, not only the response");
    }

    [Fact]
    public async Task An_approval_with_a_foreign_review_id_leaves_the_product_and_the_review_untouched()
    {
        var seeded = await DraftProductWithReviewAsync();
        var admin = await _host.ActorAsync([RoleCodes.Admin]);
        var response = await S11Http.SendAsync(admin.Client, HttpMethod.Post,
            $"/api/v1/admin/products/{seeded.ProductId}/approve", new { reviewRequestId = Guid.NewGuid() });
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        await using var db = _host.CreateContext();
        (await db.Products.AsNoTracking().SingleAsync(p => p.Id == seeded.ProductId))
            .Status.Should().Be(ProductStatus.Draft);
        (await db.ProductReviewRequests.AsNoTracking().SingleAsync(r => r.Id == seeded.ReviewId))
            .Status.Should().Be(ProductReviewRequestStatus.Pending);
    }
}
