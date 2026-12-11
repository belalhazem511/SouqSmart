using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// One revision of a product submission (`product_review_requests`). Approval is per revision,
/// never per product: the reviewer approves the snapshot that was submitted, and the product
/// cannot publish while the snapshot differs from the live shared fields (INV-15, §12).
/// </summary>
public sealed class ProductReviewRequest : AuditableEntity
{
    private ProductReviewRequest()
    {
    }

    public Guid ProductId { get; private set; }

    public Guid SubmittedByUserId { get; private set; }

    /// <summary>Null for a platform submission.</summary>
    public Guid? CompanyId { get; private set; }

    public ProductReviewRequestStatus Status { get; private set; } = ProductReviewRequestStatus.Pending;

    public int Revision { get; private set; } = 1;

    /// <summary>Reviewer feedback. Rejection reasons are stored as JSON so both languages survive.</summary>
    public string? ReviewNotes { get; private set; }

    /// <summary>The submitted shared fields, as canonical JSON.</summary>
    public string Snapshot { get; private set; } = "{}";

    /// <summary>SHA-256 of <see cref="Snapshot"/>; compared with the live product at approval.</summary>
    public string SnapshotHash { get; private set; } = string.Empty;

    public Guid? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public static ProductReviewRequest Submit(
        Guid productId,
        Guid submittedByUserId,
        Guid? companyId,
        int revision,
        string snapshot,
        string snapshotHash,
        DateTimeOffset now)
    {
        if (revision < 1)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new ProductReviewRequest
        {
            ProductId = productId,
            SubmittedByUserId = submittedByUserId,
            CompanyId = companyId,
            Status = ProductReviewRequestStatus.Pending,
            Revision = revision,
            Snapshot = snapshot,
            SnapshotHash = snapshotHash,
            CreatedAt = now,
        };
    }

    public bool IsOpen => Status == ProductReviewRequestStatus.Pending;

    /// <summary>`Pending → Approved`. The caller applies the snapshot; this row only records the decision.</summary>
    public void Approve(Guid reviewerId, string? note, DateTimeOffset now)
    {
        if (Status != ProductReviewRequestStatus.Pending)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = ProductReviewRequestStatus.Approved;
        ReviewedBy = reviewerId;
        ReviewedAt = now;
        ReviewNotes = note;
        MarkUpdated(now);
    }

    /// <summary>`Pending → Rejected`. A live product keeps its approved values; the row keeps the reason.</summary>
    public void Reject(Guid reviewerId, string reasonJson, DateTimeOffset now)
    {
        if (Status != ProductReviewRequestStatus.Pending)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = ProductReviewRequestStatus.Rejected;
        ReviewedBy = reviewerId;
        ReviewedAt = now;
        ReviewNotes = reasonJson;
        MarkUpdated(now);
    }

    /// <summary>`Pending / ChangesRequested → Withdrawn`, by the submitting company.</summary>
    public void Withdraw(DateTimeOffset now)
    {
        if (Status is not (ProductReviewRequestStatus.Pending or ProductReviewRequestStatus.ChangesRequested))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = ProductReviewRequestStatus.Withdrawn;
        MarkUpdated(now);
    }
}
