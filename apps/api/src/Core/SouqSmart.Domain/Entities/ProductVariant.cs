using SouqSmart.Domain.Catalog;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A sellable configuration of a product (`product_variants`). `Attributes` is the canonical
/// `jsonb` text of <see cref="VariantAttributes"/>; `Sku` and `Barcode` are unique platform-wide.
/// </summary>
public sealed class ProductVariant : AuditableEntity
{
    private ProductVariant()
    {
    }

    public Guid ProductId { get; private set; }

    public string Sku { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string? Barcode { get; private set; }

    /// <summary>Canonical JSON: `{ "color": "red", "width_cm": "100" }` (OD-44).</summary>
    public string Attributes { get; private set; } = VariantAttributes.Empty;

    public int? WeightGrams { get; private set; }

    public int? LengthMm { get; private set; }

    public int? WidthMm { get; private set; }

    public int? HeightMm { get; private set; }

    public bool IsDefault { get; private set; }

    public ProductVariantStatus Status { get; private set; } = ProductVariantStatus.Active;

    public DateTimeOffset? ArchivedAt { get; private set; }

    public static ProductVariant Create(
        Guid productId,
        string sku,
        string nameAr,
        string nameEn,
        string? barcode,
        IReadOnlyDictionary<string, string>? attributes,
        int? weightGrams,
        int? lengthMm,
        int? widthMm,
        int? heightMm,
        bool isDefault,
        DateTimeOffset now) => new()
    {
        ProductId = productId,
        Sku = sku.Trim(),
        NameAr = nameAr.Trim(),
        NameEn = nameEn.Trim(),
        Barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim(),
        Attributes = VariantAttributes.Canonicalize(attributes),
        WeightGrams = weightGrams,
        LengthMm = lengthMm,
        WidthMm = widthMm,
        HeightMm = heightMm,
        IsDefault = isDefault,
        Status = ProductVariantStatus.Active,
        CreatedAt = now,
    };

    public bool IsPubliclyVisible => Status == ProductVariantStatus.Active && ArchivedAt is null;
}
