namespace SouqSmart.Application.Features.Companies;

public sealed record CompanyTypeDto(Guid Id, string Code, string NameAr, string NameEn);

public sealed record CompanyRatingDto(decimal Average, int Count);

/// <summary>Public list row. Never carries tax id, registers, documents or reviewer notes.</summary>
public sealed record CompanySummaryDto(
    Guid Id,
    string Slug,
    string NameAr,
    string NameEn,
    string? LogoUrl,
    CompanyTypeDto CompanyType,
    IReadOnlyList<string> Badges,
    CompanyRatingDto Rating,
    bool IsVerified,
    IReadOnlyList<string>? ServiceAreas);

/// <summary>
/// The company address is three plain names, not a full `AddressDto`: a company has no
/// customer profile. Recorded as a divergence in `contracts/companies.md`.
/// </summary>
public sealed record CompanyAddressDto(string? Governorate, string? City, string? Line1);

public sealed record CompanyContactDto(string Phone, string Email, string? Website);

public sealed record CompanyDetailDto(
    Guid Id,
    string Slug,
    string NameAr,
    string NameEn,
    string? DescriptionAr,
    string? DescriptionEn,
    string? LogoUrl,
    CompanyTypeDto CompanyType,
    IReadOnlyList<string> Badges,
    CompanyRatingDto Rating,
    bool IsVerified,
    string Status,
    DateTimeOffset? ApprovedAt,
    CompanyAddressDto Address,
    CompanyContactDto Contact,
    string? WorkingHours,
    int ProductCount,
    bool ShipsNationwide);

/// <summary>`productCount` is 0 until S3/S5 create products and offers; the field is honest.</summary>
public sealed record DocumentDto(
    Guid Id,
    string Type,
    Guid FileAssetId,
    string Status,
    string? RejectionReason,
    DateTimeOffset UploadedAt,
    DateOnly? ExpiresAt);

public sealed record ApplicationStatusDto(
    Guid CompanyId,
    string Status,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ReviewedAt,
    string? ReviewerNoteAr,
    string? ReviewerNoteEn,
    IReadOnlyList<string> RequiredDocuments,
    IReadOnlyList<string> MissingFields,
    string NextAction);

/// <summary>`GET /vendor/profile` — always readable, in every status, so the vendor sees why.</summary>
public sealed record VendorCompanyDto(
    CompanyDetailDto Company,
    ApplicationStatusDto Application,
    IReadOnlyList<DocumentDto> Documents,
    IReadOnlyList<string> ServiceAreaLabels,
    bool SellingPaused);

/// <summary>Admin row. `gmv` stays `TBD(OD-02)` and is omitted rather than faked.</summary>
public sealed record AdminCompanyDto(
    Guid Id,
    string Slug,
    string NameAr,
    string NameEn,
    CompanyTypeDto CompanyType,
    string Status,
    bool IsVerified,
    bool SellingPaused,
    int DocumentsRequired,
    int DocumentsVerified,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ReviewedAt,
    Guid? ReviewerId,
    DateTimeOffset CreatedAt);

public sealed record AdminCompanyDetailDto(
    AdminCompanyDto Company,
    CompanyDetailDto Detail,
    IReadOnlyList<DocumentDto> Documents,
    ApplicationStatusDto Application);
