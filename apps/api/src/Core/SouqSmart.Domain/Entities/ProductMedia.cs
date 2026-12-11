using SouqSmart.Domain.Enums;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// An ordered media row of a product (`product_media`). Exactly one row per product may be the
/// primary image while it is not archived (INV-12). The binary lives behind `FileAsset`.
/// </summary>
public sealed class ProductMedia : AuditableEntity
{
    private ProductMedia()
    {
    }

    public Guid ProductId { get; private set; }

    public Guid FileAssetId { get; private set; }

    public ProductMediaType MediaType { get; private set; } = ProductMediaType.Image;

    public int SortOrder { get; private set; }

    public string? AltAr { get; private set; }

    public string? AltEn { get; private set; }

    public bool IsPrimary { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public static ProductMedia Create(
        Guid productId,
        Guid fileAssetId,
        ProductMediaType mediaType,
        int sortOrder,
        string? altAr,
        string? altEn,
        bool isPrimary,
        DateTimeOffset now) => new()
    {
        ProductId = productId,
        FileAssetId = fileAssetId,
        MediaType = mediaType,
        SortOrder = sortOrder,
        AltAr = altAr,
        AltEn = altEn,
        IsPrimary = isPrimary,
        CreatedAt = now,
    };

    public bool IsPubliclyVisible => ArchivedAt is null;
}
