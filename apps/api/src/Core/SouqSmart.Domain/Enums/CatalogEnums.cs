namespace SouqSmart.Domain.Enums;

/// <summary>The §12 product states. Publication preconditions are checked by S4's route.</summary>
public enum ProductStatus
{
    Draft,
    PendingReview,
    Published,
    Rejected,
    Archived,
}

public enum ProductVariantStatus
{
    Active,
    Discontinued,
    Archived,
}

public enum BrandStatus
{
    Active,
    Archived,
}

/// <summary>Also the media kind of a product asset (image, video, document, manual).</summary>
public enum ProductMediaType
{
    Image,
    Video,
    Document,
    Manual,
}

/// <summary>Drives filter value coercion in `02-catalog-filtering.md` §3.</summary>
public enum AttributeDataType
{
    Text,
    Number,
    Boolean,
    Enum,
}
