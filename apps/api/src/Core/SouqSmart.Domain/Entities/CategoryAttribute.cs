namespace SouqSmart.Domain.Entities;

/// <summary>
/// The link that makes an attribute usable in a category (`category_attributes`). This is the
/// row the filtering contract reads: `isFilterable` comes from the attribute, `isRequired`
/// may be overridden per category.
/// </summary>
public sealed class CategoryAttribute : AuditableEntity
{
    private CategoryAttribute()
    {
    }

    public Guid CategoryId { get; private set; }

    public Guid AttributeId { get; private set; }

    public bool IsRequired { get; private set; }

    public int SortOrder { get; private set; }

    public static CategoryAttribute Link(
        Guid categoryId,
        Guid attributeId,
        bool isRequired,
        int sortOrder,
        DateTimeOffset now) => new()
    {
        CategoryId = categoryId,
        AttributeId = attributeId,
        IsRequired = isRequired,
        SortOrder = sortOrder,
        CreatedAt = now,
    };
}
