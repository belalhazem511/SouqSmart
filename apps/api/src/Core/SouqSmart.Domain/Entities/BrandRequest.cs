using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A vendor's request to create a brand (`brand_requests`). A request is never a brand: only an
/// admin approval creates one, and the created id is recorded for audit (§13).
/// </summary>
public sealed class BrandRequest : AuditableEntity
{
    private BrandRequest()
    {
    }

    public Guid RequestedByCompanyId { get; private set; }

    public string NameAr { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public Guid? LogoFileId { get; private set; }

    public string? Website { get; private set; }

    public string? Note { get; private set; }

    public BrandRequestStatus Status { get; private set; } = BrandRequestStatus.Pending;

    public Guid? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? Reason { get; private set; }

    public Guid? CreatedBrandId { get; private set; }

    public static BrandRequest Submit(
        Guid companyId,
        string nameAr,
        string nameEn,
        Guid? logoFileId,
        string? website,
        string? note,
        DateTimeOffset now) => new()
    {
        RequestedByCompanyId = companyId,
        NameAr = nameAr.Trim(),
        NameEn = nameEn.Trim(),
        LogoFileId = logoFileId,
        Website = website,
        Note = note,
        Status = BrandRequestStatus.Pending,
        CreatedAt = now,
    };

    public bool IsPending => Status == BrandRequestStatus.Pending;

    /// <summary>`Pending → Approved`, with the brand the reviewer created.</summary>
    public void Approve(Guid reviewerId, Guid brandId, DateTimeOffset now)
    {
        if (Status != BrandRequestStatus.Pending)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = BrandRequestStatus.Approved;
        CreatedBrandId = brandId;
        ReviewedBy = reviewerId;
        ReviewedAt = now;
        MarkUpdated(now);
    }

    public void Reject(Guid reviewerId, string reason, DateTimeOffset now)
    {
        if (Status != BrandRequestStatus.Pending)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = BrandRequestStatus.Rejected;
        Reason = reason;
        ReviewedBy = reviewerId;
        ReviewedAt = now;
        MarkUpdated(now);
    }
}
