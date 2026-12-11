using SouqSmart.Domain.Enums;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A specification definition (`attributes`). The `code` is the stable machine key used by
/// variant attributes and by `attr.<code>` filters; it never changes.
/// </summary>
public sealed class Attribute : AuditableEntity
{
    private Attribute()
    {
    }

    public string Code { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public AttributeDataType DataType { get; private set; } = AttributeDataType.Text;

    public string? Unit { get; private set; }

    /// <summary>Only a filterable attribute may appear as `attr.<code>` (filtering contract §2).</summary>
    public bool IsFilterable { get; private set; }

    /// <summary>Default for a new category link; `CategoryAttribute.IsRequired` overrides it.</summary>
    public bool IsRequired { get; private set; }

    /// <summary>True for colour/size style attributes: their values distinguish variants.</summary>
    public bool IsVariantAxis { get; private set; }

    public bool IsActive { get; private set; } = true;

    public int SortOrder { get; private set; }

    public static Attribute Create(
        string code,
        string nameAr,
        string nameEn,
        AttributeDataType dataType,
        string? unit,
        bool isFilterable,
        bool isRequired,
        bool isVariantAxis,
        int sortOrder,
        DateTimeOffset now) => new()
    {
        Code = code.Trim().ToLowerInvariant(),
        NameAr = nameAr.Trim(),
        NameEn = nameEn.Trim(),
        DataType = dataType,
        Unit = unit,
        IsFilterable = isFilterable,
        IsRequired = isRequired,
        IsVariantAxis = isVariantAxis,
        IsActive = true,
        SortOrder = sortOrder,
        CreatedAt = now,
    };

    public bool IsPubliclyVisible => IsActive;
}
