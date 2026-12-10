using SouqSmart.Domain.Catalog;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// The shared catalogue record (`products`). The platform owns it; a vendor only references it
/// through an offer (S5). Public reads see `Published` non-archived rows only (INV-08).
/// </summary>
public sealed class Product : AuditableEntity
{
    /// <summary>The bilingual fields a product needs before publication (OD-17, INV-10).</summary>
    public static readonly IReadOnlyList<string> PublicationFields =
        ["nameAr", "nameEn", "shortDescriptionAr", "shortDescriptionEn", "descriptionAr", "descriptionEn"];

    private Product()
    {
    }

    public string Slug { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? ShortDescriptionAr { get; private set; }

    public string? ShortDescriptionEn { get; private set; }

    public string? DescriptionAr { get; private set; }

    public string? DescriptionEn { get; private set; }

    public Guid? BrandId { get; private set; }

    public Guid CategoryId { get; private set; }

    public ProductStatus Status { get; private set; } = ProductStatus.Draft;

    public Guid? SubmittedByCompanyId { get; private set; }

    public Guid? ApprovedBy { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public bool IsFeatured { get; private set; }

    public decimal RatingAverage { get; private set; }

    public int RatingCount { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    /// <summary>Normalized `nameAr + nameEn`, the column the trigram index searches (ADR-12).</summary>
    public string SearchText { get; private set; } = null!;

    public static Product Create(
        string slug,
        string nameAr,
        string nameEn,
        string? shortDescriptionAr,
        string? shortDescriptionEn,
        string? descriptionAr,
        string? descriptionEn,
        Guid? brandId,
        Guid categoryId,
        Guid? submittedByCompanyId,
        DateTimeOffset now) => new()
    {
        Slug = slug.Trim().ToLowerInvariant(),
        NameAr = nameAr.Trim(),
        NameEn = nameEn.Trim(),
        ShortDescriptionAr = shortDescriptionAr,
        ShortDescriptionEn = shortDescriptionEn,
        DescriptionAr = descriptionAr,
        DescriptionEn = descriptionEn,
        BrandId = brandId,
        CategoryId = categoryId,
        SubmittedByCompanyId = submittedByCompanyId,
        Status = ProductStatus.Draft,
        SearchText = Catalog.SearchText.For(nameAr, nameEn),
        CreatedAt = now,
    };

    public bool IsPubliclyVisible => Status == ProductStatus.Published && ArchivedAt is null;

    /// <summary>
    /// The field-level reasons a product cannot be published (INV-10, OD-17). S4's publish route
    /// turns this into field errors; S3 proves the rule exists. An empty list means publishable,
    /// provided the caller also supplied a variant and a primary image.
    /// </summary>
    public IReadOnlyList<string> PublicationBlockers(bool hasActiveVariant, bool hasPrimaryImage)
    {
        var blockers = new List<string>();

        if (string.IsNullOrWhiteSpace(NameAr))
        {
            blockers.Add("nameAr");
        }

        if (string.IsNullOrWhiteSpace(NameEn))
        {
            blockers.Add("nameEn");
        }

        if (string.IsNullOrWhiteSpace(ShortDescriptionAr))
        {
            blockers.Add("shortDescriptionAr");
        }

        if (string.IsNullOrWhiteSpace(ShortDescriptionEn))
        {
            blockers.Add("shortDescriptionEn");
        }

        if (string.IsNullOrWhiteSpace(DescriptionAr))
        {
            blockers.Add("descriptionAr");
        }

        if (string.IsNullOrWhiteSpace(DescriptionEn))
        {
            blockers.Add("descriptionEn");
        }

        if (!hasActiveVariant)
        {
            blockers.Add("variants");
        }

        if (!hasPrimaryImage)
        {
            blockers.Add("media");
        }

        return blockers;
    }

    /// <summary>
    /// Applies an approved revision. Only the shared fields move; variants, media, offers and
    /// order snapshots are untouched (INV-32). Called by the approval handler alone.
    /// </summary>
    public void ApplySharedFields(
        string nameAr,
        string nameEn,
        string? shortDescriptionAr,
        string? shortDescriptionEn,
        string? descriptionAr,
        string? descriptionEn,
        Guid? brandId,
        Guid categoryId,
        DateTimeOffset now)
    {
        NameAr = nameAr.Trim();
        NameEn = nameEn.Trim();
        ShortDescriptionAr = shortDescriptionAr;
        ShortDescriptionEn = shortDescriptionEn;
        DescriptionAr = descriptionAr;
        DescriptionEn = descriptionEn;
        BrandId = brandId;
        CategoryId = categoryId;
        SearchText = Catalog.SearchText.For(NameAr, NameEn);
        MarkUpdated(now);
    }

    /// <summary>
    /// `Draft | PendingReview | Published | Rejected → Archived` (OD-21: no delete). Archiving is
    /// idempotent in effect but a second call is refused, so a caller cannot move the date.
    /// </summary>
    public void Archive(DateTimeOffset now)
    {
        if (ArchivedAt is not null)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = ProductStatus.Archived;
        ArchivedAt = now;
        MarkUpdated(now);
    }

    /// <summary>`Draft/PendingReview → Published`. Only a complete, bilingual product may pass.</summary>
    public void Publish(bool hasActiveVariant, bool hasPrimaryImage, DateTimeOffset now)
    {
        if (Status is not (ProductStatus.Draft or ProductStatus.PendingReview))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var blockers = PublicationBlockers(hasActiveVariant, hasPrimaryImage);

        if (blockers.Count > 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        Status = ProductStatus.Published;
        PublishedAt = now;
        MarkUpdated(now);
    }
}
