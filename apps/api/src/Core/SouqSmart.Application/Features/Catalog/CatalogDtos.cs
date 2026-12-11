namespace SouqSmart.Application.Features.Catalog;

/// <summary>
/// Money as the contract defines it (OD-16: `numeric(18,2)`, EGP only at launch, OD-08).
/// Until S5 there is no offer, so every price field in S3 is `null`.
/// </summary>
public sealed record MoneyDto(decimal Amount, string Currency);

public sealed record BrandRefDto(Guid Id, string NameAr, string NameEn);

public sealed record CategoryRefDto(Guid Id, string NameAr, string NameEn, string Slug);

/// <summary>
/// `url` stays `null` while no storage provider is configured (ADR-12): the metadata is real,
/// the signed link is not. A client shows a placeholder, never a public bucket URL.
/// </summary>
public sealed record MediaDto(
    Guid Id,
    string? Url,
    string? AltAr,
    string? AltEn,
    bool IsPrimary,
    int SortOrder,
    int? Width,
    int? Height);

public sealed record RatingDto(decimal Average, int Count);

public sealed record ProductCardDto(
    Guid Id,
    string Slug,
    string NameAr,
    string NameEn,
    BrandRefDto? Brand,
    CategoryRefDto Category,
    MediaDto? PrimaryImage,
    MoneyDto? PriceFrom,
    MoneyDto? PriceTo,
    string Currency,
    bool InStock,
    RatingDto Rating,
    string[] Badges,
    int SellerCount);

public sealed record VariantAttributeDto(string Code, string? ValueCode, string? ValueAr, string? ValueEn);

public sealed record VariantDto(
    Guid Id,
    string Sku,
    string? Barcode,
    string NameAr,
    string NameEn,
    VariantAttributeDto[] Attributes,
    MoneyDto? PriceFrom,
    int AvailableQuantity,
    bool IsDefault,
    MediaDto[] Media);

public sealed record ProductAttributeValueDto(Guid ValueId, string Code, string ValueAr, string ValueEn);

public sealed record ProductAttributeDto(
    Guid AttributeId,
    string Code,
    string NameAr,
    string NameEn,
    string? Group,
    ProductAttributeValueDto[] Values);

public sealed record SpecificationDto(
    string Code,
    string NameAr,
    string NameEn,
    string? Unit,
    string? ValueCode,
    string? ValueAr,
    string? ValueEn);

public sealed record ProductDetailDto(
    ProductCardDto Card,
    string? DescriptionAr,
    string? DescriptionEn,
    string? ShortDescriptionAr,
    string? ShortDescriptionEn,
    ProductAttributeDto[] Attributes,
    VariantDto[] Variants,
    MediaDto[] Media,
    SpecificationDto[] Specifications,
    RatingDto ReviewSummary);

public sealed record BrandDto(
    Guid Id,
    string Slug,
    string NameAr,
    string NameEn,
    string? LogoUrl,
    int ProductCount,
    bool IsVerified);

public sealed record CategoryTreeDto(
    Guid Id,
    string Slug,
    string NameAr,
    string NameEn,
    Guid? ParentId,
    string? IconUrl,
    int ProductCount,
    CategoryTreeDto[] Children);

public sealed record CategoryAttributeValueDto(Guid Id, string Code, string ValueAr, string ValueEn);

public sealed record CategoryAttributeDto(
    Guid AttributeId,
    string Code,
    string NameAr,
    string NameEn,
    string DataType,
    string? Unit,
    bool IsFilterable,
    bool IsRequired,
    bool IsVariantAxis,
    string? Group,
    CategoryAttributeValueDto[]? Values);

public sealed record CompareValueDto(Guid ProductId, string? ValueAr, string? ValueEn, string? ValueCode);

public sealed record CompareAttributeDto(
    string Code,
    string NameAr,
    string NameEn,
    string? Unit,
    CompareValueDto[] Values,
    bool AllEqual);

public sealed record CompareResultDto(
    ProductCardDto[] Products,
    CompareAttributeDto[] Attributes,
    string[] Differentiators);

public sealed record SearchResultDto(
    Common.Models.CursorPage<ProductCardDto> Products,
    BrandDto[] Brands,
    CategoryTreeDto[] Categories,
    string[] Suggestions,
    int TotalApprox);
