namespace SouqSmart.Domain.Entities;

/// <summary>Reference data: what kind of vendor a company is. Seeded, never deleted.</summary>
public sealed class CompanyType
{
    private CompanyType()
    {
    }

    /// <summary>Used by the migration seed and the test double; production rows come from the database.</summary>
    public static CompanyType Create(Guid id, string code, string nameAr, string nameEn, int sortOrder = 0) => new()
    {
        Id = id,
        Code = code,
        NameAr = nameAr,
        NameEn = nameEn,
        SortOrder = sortOrder,
    };

    public Guid Id { get; private set; }

    public string Code { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? DescriptionAr { get; private set; }

    public string? DescriptionEn { get; private set; }

    public bool IsActive { get; private set; } = true;

    public int SortOrder { get; private set; }
}

/// <summary>
/// A company document. The bytes live in object storage; this row is the review state.
/// Rows are kept for history: a replacement creates a new row, it never edits the old one.
/// </summary>
public sealed class CompanyDocument : AuditableEntity
{
    private CompanyDocument()
    {
    }

    public Guid CompanyId { get; private set; }

    public Guid FileAssetId { get; private set; }

    public Enums.CompanyDocumentType DocumentType { get; private set; }

    public Enums.CompanyDocumentStatus Status { get; private set; } = Enums.CompanyDocumentStatus.Pending;

    public DateOnly? IssuedAt { get; private set; }

    public DateOnly? ExpiresAt { get; private set; }

    public Guid? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public static CompanyDocument Submit(
        Guid companyId,
        Guid fileAssetId,
        Enums.CompanyDocumentType documentType,
        DateTimeOffset now,
        DateOnly? expiresAt = null) => new()
    {
        CompanyId = companyId,
        FileAssetId = fileAssetId,
        DocumentType = documentType,
        Status = Enums.CompanyDocumentStatus.Pending,
        ExpiresAt = expiresAt,
        CreatedAt = now,
    };

    public bool IsUsable => Status is Enums.CompanyDocumentStatus.Pending or Enums.CompanyDocumentStatus.Verified;

    public void MarkVerified(Guid reviewerId, DateTimeOffset now)
    {
        Status = Enums.CompanyDocumentStatus.Verified;
        ReviewedBy = reviewerId;
        ReviewedAt = now;
        MarkUpdated(now);
    }
}

/// <summary>Awarded badge. Revoking sets an expiry; the row is never deleted.</summary>
public sealed class CompanyBadge
{
    private CompanyBadge()
    {
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid CompanyId { get; private set; }

    public Enums.CompanyBadgeType BadgeType { get; private set; }

    public DateTimeOffset AwardedAt { get; private set; }

    public DateTimeOffset? ExpiresAt { get; private set; }

    public Guid? AwardedBy { get; private set; }

    public string? Reason { get; private set; }

    public static CompanyBadge Award(
        Guid companyId,
        Enums.CompanyBadgeType badgeType,
        DateTimeOffset now,
        Guid? awardedBy = null) => new()
    {
        CompanyId = companyId,
        BadgeType = badgeType,
        AwardedAt = now,
        AwardedBy = awardedBy,
    };

    public bool IsActive(DateTimeOffset now) => ExpiresAt is null || ExpiresAt > now;
}

/// <summary>
/// Coverage row. Shipping and installation are separate rows so a company can offer one
/// without the other.
/// </summary>
public sealed class ServiceArea : AuditableEntity
{
    private ServiceArea()
    {
    }

    public Guid CompanyId { get; private set; }

    public Enums.ServiceKind ServiceKind { get; private set; }

    public string CountryCode { get; private set; } = "EG";

    public string Governorate { get; private set; } = null!;

    public string City { get; private set; } = string.Empty;

    public string District { get; private set; } = string.Empty;

    public bool IsActive { get; private set; } = true;

    public static ServiceArea Create(
        Guid companyId,
        Enums.ServiceKind serviceKind,
        string governorate,
        string city,
        string district,
        DateTimeOffset now) => new()
    {
        CompanyId = companyId,
        ServiceKind = serviceKind,
        Governorate = governorate,
        City = city,
        District = district,
        CreatedAt = now,
    };
}

/// <summary>One reviewer decision per submitted revision. The audit object of an approval.</summary>
public sealed class CompanyApprovalReview : AuditableEntity
{
    private CompanyApprovalReview()
    {
    }

    public Guid CompanyId { get; private set; }

    public int Revision { get; private set; }

    public Enums.ApprovalReviewStatus Status { get; private set; } = Enums.ApprovalReviewStatus.Pending;

    public Guid? ReviewerId { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? NoteAr { get; private set; }

    public string? NoteEn { get; private set; }

    public Enums.CompanyRejectionReason? ReasonCode { get; private set; }

    public static CompanyApprovalReview Open(Guid companyId, int revision, DateTimeOffset now) => new()
    {
        CompanyId = companyId,
        Revision = revision,
        Status = Enums.ApprovalReviewStatus.Pending,
        SubmittedAt = now,
        CreatedAt = now,
    };

    public void Approve(Guid reviewerId, DateTimeOffset now, string? noteAr = null, string? noteEn = null)
    {
        Status = Enums.ApprovalReviewStatus.Approved;
        ReviewerId = reviewerId;
        DecidedAt = now;
        NoteAr = noteAr;
        NoteEn = noteEn;
        MarkUpdated(now);
    }

    public void Reject(
        Guid reviewerId,
        DateTimeOffset now,
        Enums.CompanyRejectionReason reasonCode,
        string noteAr,
        string noteEn)
    {
        Status = Enums.ApprovalReviewStatus.Rejected;
        ReviewerId = reviewerId;
        DecidedAt = now;
        ReasonCode = reasonCode;
        NoteAr = noteAr;
        NoteEn = noteEn;
        MarkUpdated(now);
    }
}
