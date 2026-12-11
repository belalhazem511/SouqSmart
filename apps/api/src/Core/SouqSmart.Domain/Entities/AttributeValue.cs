namespace SouqSmart.Domain.Entities;

/// <summary>
/// An allowed value of an enum attribute (`attribute_values`). Variant attributes store the
/// `Code`, never the localized text, so switching language never changes filtering.
/// </summary>
public sealed class AttributeValue : AuditableEntity
{
    private AttributeValue()
    {
    }

    public Guid AttributeId { get; private set; }

    public string Code { get; private set; } = null!;

    public string ValueAr { get; private set; } = null!;

    public string ValueEn { get; private set; } = null!;

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static AttributeValue Create(
        Guid attributeId,
        string code,
        string valueAr,
        string valueEn,
        int sortOrder,
        DateTimeOffset now) => new()
    {
        AttributeId = attributeId,
        Code = code.Trim().ToLowerInvariant(),
        ValueAr = valueAr.Trim(),
        ValueEn = valueEn.Trim(),
        SortOrder = sortOrder,
        IsActive = true,
        CreatedAt = now,
    };
}
