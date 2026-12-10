using SouqSmart.Domain.Catalog;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A manufacturer/mark (`brands`). Platform-owned; vendors ask for a new one through S4's
/// `BrandRequest`. No row is deleted: archival only (OD-21).
/// </summary>
public sealed class Brand : AuditableEntity
{
    private Brand()
    {
    }

    public string Slug { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? DescriptionAr { get; private set; }

    public string? DescriptionEn { get; private set; }

    public Guid? LogoFileId { get; private set; }

    public bool IsVerified { get; private set; }

    public BrandStatus Status { get; private set; } = BrandStatus.Active;

    public DateTimeOffset? ArchivedAt { get; private set; }

    /// <summary>Normalized `nameAr + nameEn`, the column the trigram index searches (ADR-12).</summary>
    public string SearchText { get; private set; } = null!;

    public static Brand Create(
        string slug,
        string nameAr,
        string nameEn,
        string? descriptionAr,
        string? descriptionEn,
        Guid? logoFileId,
        bool isVerified,
        DateTimeOffset now) => new()
    {
        Slug = slug.Trim().ToLowerInvariant(),
        NameAr = nameAr.Trim(),
        NameEn = nameEn.Trim(),
        DescriptionAr = descriptionAr,
        DescriptionEn = descriptionEn,
        LogoFileId = logoFileId,
        IsVerified = isVerified,
        Status = BrandStatus.Active,
        SearchText = Catalog.SearchText.For(nameAr, nameEn),
        CreatedAt = now,
    };

    public bool IsPubliclyVisible => Status == BrandStatus.Active && ArchivedAt is null;

    /// <summary>Archival only, never a delete (OD-21); an archived brand disappears from browse.</summary>
    public void Archive(DateTimeOffset now)
    {
        Status = BrandStatus.Archived;
        ArchivedAt = now;
        MarkUpdated(now);
    }
}
