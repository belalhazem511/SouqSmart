using SouqSmart.Domain.Catalog;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A node of the category tree (`categories`). Self-referencing; the depth limit is enforced
/// by the admin routes (S4), not by a database trick.
/// </summary>
public sealed class Category : AuditableEntity
{
    /// <summary>The contract allows a four-level tree (`GET /categories?depth=1..4`).</summary>
    public const int MaximumDepth = 4;

    private Category()
    {
    }

    public Guid? ParentId { get; private set; }

    public string Slug { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? DescriptionAr { get; private set; }

    public string? DescriptionEn { get; private set; }

    public Guid? IconFileId { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; } = true;

    public DateTimeOffset? ArchivedAt { get; private set; }

    /// <summary>Normalized `nameAr + nameEn`, the column the trigram index searches (ADR-12).</summary>
    public string SearchText { get; private set; } = null!;

    public static Category Create(
        Guid? parentId,
        string slug,
        string nameAr,
        string nameEn,
        string? descriptionAr,
        string? descriptionEn,
        Guid? iconFileId,
        int sortOrder,
        DateTimeOffset now) => new()
    {
        ParentId = parentId,
        Slug = slug.Trim().ToLowerInvariant(),
        NameAr = nameAr.Trim(),
        NameEn = nameEn.Trim(),
        DescriptionAr = descriptionAr,
        DescriptionEn = descriptionEn,
        IconFileId = iconFileId,
        SortOrder = sortOrder,
        IsActive = true,
        SearchText = Catalog.SearchText.For(nameAr, nameEn),
        CreatedAt = now,
    };

    public bool IsPubliclyVisible => IsActive && ArchivedAt is null;

    /// <summary>Hides the node and, through the visibility rule, every branch under it (INV-08).</summary>
    public void Deactivate(DateTimeOffset now)
    {
        IsActive = false;
        MarkUpdated(now);
    }
}
