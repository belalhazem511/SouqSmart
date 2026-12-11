namespace SouqSmart.Application.Features.Catalog.Governance;

/// <summary>`VendorProductDto` of `contracts/vendor-catalog.md`.</summary>
public sealed record VendorProductDto(
    Guid Id,
    string Slug,
    string Status,
    string ReviewStatus,
    string NameAr,
    string NameEn,
    BrandRefDto? Brand,
    CategoryRefDto Category,
    int VariantCount,
    int OfferCount,
    MediaDto? PrimaryImage,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? PublishedAt,
    string? RejectionReason,
    bool HasPendingReview);

/// <summary>`AdminProductDto` of `contracts/admin.md`.</summary>
public sealed record AdminProductDto(
    Guid Id,
    string NameAr,
    string NameEn,
    string[] Skus,
    BrandRefDto? Brand,
    CategoryRefDto Category,
    AdminCompanyRefDto? Company,
    string Status,
    string? ReviewStatus,
    int? ReviewRevision,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? SlaDueAt,
    bool HasMedia,
    bool HasBilingualContent,
    string[] ChangesSummary,
    string? RejectionReason);

public sealed record AdminCompanyRefDto(Guid Id, string NameEn);

public sealed record BrandRequestDto(
    Guid Id,
    string NameAr,
    string NameEn,
    Guid? LogoFileId,
    string? Website,
    string Status,
    Guid? CreatedBrandId,
    Guid? CompanyId,
    string? CompanyNameEn,
    DateTimeOffset CreatedAt);

public sealed record CategoryRequestDto(
    Guid Id,
    string NameAr,
    string NameEn,
    Guid? ParentCategoryId,
    string Status,
    Guid? CreatedCategoryId,
    Guid? CompanyId,
    string? CompanyNameEn,
    DateTimeOffset CreatedAt);

public sealed record ImportRowErrorDto(
    int Row,
    string Column,
    string Code,
    string MessageAr,
    string MessageEn);

public sealed record ImportRowPreviewDto(
    int Row,
    string? NameEn,
    string? Sku,
    string? CategoryName,
    bool Valid);

public sealed record ImportPreviewDto(
    Guid JobId,
    string Status,
    int TotalRows,
    int ValidRows,
    int InvalidRows,
    ImportRowErrorDto[] Errors,
    bool Truncated,
    ImportRowPreviewDto[] Sample);

public sealed record ImportJobDto(Guid JobId, string Status, int AppliedRows, int FailedRows);

public sealed record CompatibilityConditionDto(string Ar, string En);

public sealed record CompatibilityEvidenceDto(string Type, string? Reference, DateTimeOffset? VerifiedAt, Guid? VerifiedBy);

public sealed record CompatibilityResultDto(
    string Result,
    CompatibilityConditionDto[] Conditions,
    CompatibilityEvidenceDto? Evidence,
    Guid? RuleId);
