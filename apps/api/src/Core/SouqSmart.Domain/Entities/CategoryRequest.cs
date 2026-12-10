using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A vendor's request for a new category (`category_requests`, OD-29). Approval creates the
/// `Category` and records its id; the request row stays for audit (§13).
/// </summary>
public sealed class CategoryRequest : AuditableEntity
{
    private CategoryRequest()
    {
    }

    public Guid RequestedByCompanyId { get; private set; }

    public Guid? ParentCategoryId { get; private set; }

    public string NameAr { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? DescriptionAr { get; private set; }

    public string? DescriptionEn { get; private set; }

    public Guid? IconFileId { get; private set; }

    public string? Note { get; private set; }

    public CategoryRequestStatus Status { get; private set; } = CategoryRequestStatus.Pending;

    public Guid? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? Reason { get; private set; }

    public Guid? CreatedCategoryId { get; private set; }

    public static CategoryRequest Submit(
        Guid companyId,
        Guid? parentCategoryId,
        string nameAr,
        string nameEn,
        string? descriptionAr,
        string? descriptionEn,
        Guid? iconFileId,
        string? note,
        DateTimeOffset now) => new()
    {
        RequestedByCompanyId = companyId,
        ParentCategoryId = parentCategoryId,
        NameAr = nameAr.Trim(),
        NameEn = nameEn.Trim(),
        DescriptionAr = descriptionAr,
        DescriptionEn = descriptionEn,
        IconFileId = iconFileId,
        Note = note,
        Status = CategoryRequestStatus.Pending,
        CreatedAt = now,
    };

    public bool IsPending => Status == CategoryRequestStatus.Pending;

    public void Approve(Guid reviewerId, Guid categoryId, DateTimeOffset now)
    {
        if (Status != CategoryRequestStatus.Pending)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = CategoryRequestStatus.Approved;
        CreatedCategoryId = categoryId;
        ReviewedBy = reviewerId;
        ReviewedAt = now;
        MarkUpdated(now);
    }

    public void Reject(Guid reviewerId, string reason, DateTimeOffset now)
    {
        if (Status != CategoryRequestStatus.Pending)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = CategoryRequestStatus.Rejected;
        Reason = reason;
        ReviewedBy = reviewerId;
        ReviewedAt = now;
        MarkUpdated(now);
    }
}
