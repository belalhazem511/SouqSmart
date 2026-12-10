using SouqSmart.Application.Features.Catalog.Governance;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Tests.S4;

/// <summary>
/// The rules that must hold without a database: the status machines of the governance rows, the
/// publish guard (INV-18), and the archive/shared-field transitions of `Product`.
/// </summary>
public sealed class GovernanceDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_review_revision_is_unique_per_product_and_a_decision_is_final()
    {
        var productId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        var reviewer = Guid.NewGuid();

        var review = ProductReviewRequest.Submit(
            productId, reviewer, companyId, 1, "{}", ProductReviewSnapshot.HashOf("{}"), Now);

        review.Status.Should().Be(ProductReviewRequestStatus.Pending);
        review.IsOpen.Should().BeTrue();

        review.Approve(reviewer, "looks good", Now);
        review.Status.Should().Be(ProductReviewRequestStatus.Approved);

        var act = () => review.Reject(reviewer, "{}", Now);

        (act.Should().Throw<BusinessRuleException>()).Which.Code.Should().Be(ErrorCodes.IllegalStateTransition);
    }

    [Fact]
    public void A_rejected_revision_keeps_the_reason_text_for_the_vendor()
    {
        var review = ProductReviewRequest.Submit(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, "{}", ProductReviewSnapshot.HashOf("{}"), Now);

        review.Reject(Guid.NewGuid(), "{\"code\":\"Other\",\"en\":\"nope\"}", Now);

        review.Status.Should().Be(ProductReviewRequestStatus.Rejected);
        review.ReviewNotes.Should().Contain("nope");
    }

    [Fact]
    public void A_conditional_rule_cannot_be_published_without_both_condition_texts()
    {
        var rule = CompatibilityRule.Draft(
            Guid.NewGuid(), Guid.NewGuid(), CompatibilityResult.Conditional, null, null,
            CompatibilityEvidenceType.ManufacturerSpec, "REF-1", null, Now, null, null, Now);

        var act = () => rule.Publish(Guid.NewGuid(), Now);

        (act.Should().Throw<BusinessRuleException>()).Which.Code.Should().Be(ErrorCodes.ValidationError);

        var noEvidence = CompatibilityRule.Draft(
            Guid.NewGuid(), Guid.NewGuid(), CompatibilityResult.Compatible, null, null,
            CompatibilityEvidenceType.ManufacturerSpec, "   ", null, Now, null, null, Now);

        (noEvidence.Invoking(candidate => candidate.Publish(Guid.NewGuid(), Now))
                .Should().Throw<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.ValidationError);
    }

    [Fact]
    public void A_rule_against_itself_is_refused()
    {
        var productId = Guid.NewGuid();

        var act = () => CompatibilityRule.Draft(
            productId, productId, CompatibilityResult.Compatible, null, null,
            CompatibilityEvidenceType.ManufacturerSpec, "REF", null, Now, null, null, Now);

        (act.Should().Throw<BusinessRuleException>()).Which.Code.Should().Be(ErrorCodes.ValidationError);
    }

    [Fact]
    public void An_import_job_confirms_once_and_rejects_a_second_confirm()
    {
        var job = ProductImportJob.Upload(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Csv", Now, TimeSpan.FromHours(1));

        job.Status.Should().Be(ImportJobStatus.Uploaded);

        var early = () => job.Confirm(0, 0, Now);
        (early.Should().Throw<BusinessRuleException>()).Which.Code.Should().Be(ErrorCodes.IllegalStateTransition);

        job.RecordPreview(2, 2, 0, "{}", Now);
        job.Status.Should().Be(ImportJobStatus.PreviewReady);

        job.Confirm(2, 0, Now);
        job.Status.Should().Be(ImportJobStatus.Confirmed);
        job.IsExpired(Now.AddDays(10)).Should().BeFalse();

        (job.Invoking(candidate => candidate.Confirm(2, 0, Now))
                .Should().Throw<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.IllegalStateTransition);
    }

    [Fact]
    public void A_preview_with_errors_is_Invalid_and_cannot_be_confirmed()
    {
        var job = ProductImportJob.Upload(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Csv", Now, TimeSpan.FromHours(1));

        job.RecordPreview(3, 1, 2, "{}", Now);

        job.Status.Should().Be(ImportJobStatus.Invalid);
        (job.Invoking(candidate => candidate.Confirm(1, 2, Now))
                .Should().Throw<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.IllegalStateTransition);

        job.IsExpired(Now.AddHours(2)).Should().BeTrue();
    }

    [Fact]
    public void Archiving_a_product_is_final_and_keeps_its_publication_history()
    {
        var product = Product.Create(
            "archive-me", "أرشفة", "Archive me", "short", "short", "full", "full",
            null, Guid.NewGuid(), null, Now);

        product.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now);
        product.Archive(Now);

        product.Status.Should().Be(ProductStatus.Archived);
        product.ArchivedAt.Should().Be(Now);
        product.PublishedAt.Should().NotBeNull("an archived product keeps its publication history");
        product.IsPubliclyVisible.Should().BeFalse();

        (product.Invoking(candidate => candidate.Archive(Now))
                .Should().Throw<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.IllegalStateTransition);
    }

    [Fact]
    public void A_shared_field_change_moves_the_snapshot_hash()
    {
        var product = Product.Create(
            "hash-me", "هاش", "Hash me", "short", "short", "full", "full",
            null, Guid.NewGuid(), null, Now);

        var before = ProductReviewSnapshot.Of(product);
        var after = ProductReviewSnapshot.Merged(
            product, null, "Renamed product", null, null, null, null, null, null);

        after.Hash().Should().NotBe(before.Hash());
        after.ChangedFields(product).Should().BeEquivalentTo(["nameEn"]);
        after.IsBilingualComplete.Should().BeTrue();
    }

    [Fact]
    public void A_brand_request_is_decided_once_and_approval_needs_the_brand()
    {
        var request = BrandRequest.Submit(
            Guid.NewGuid(), "علامة", "Brand", null, null, null, Now);

        request.IsPending.Should().BeTrue();
        request.Approve(Guid.NewGuid(), Guid.NewGuid(), Now);
        request.CreatedBrandId.Should().NotBeNull();

        (request.Invoking(candidate => candidate.Reject(Guid.NewGuid(), "no", Now))
                .Should().Throw<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.IllegalStateTransition);
    }
}
