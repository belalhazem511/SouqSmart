namespace SouqSmart.Application.Features.Accounts;

public sealed record CustomerProfileDto(string FullNameAr, string? FullNameEn, DateOnly? BirthDate);

public sealed record BusinessProfileDto(
    string CompanyNameAr,
    string CompanyNameEn,
    string? TaxId,
    string? Industry,
    string VerificationStatus);

/// <summary>
/// Address view. The Phase 2 contract shows `governorate`/`city` as `{id,nameAr,nameEn}`;
/// Phase 1 stores them as names (`varchar(100)`), so S1 returns the stored names and the
/// lookup objects arrive with the shipping slice (S7).
/// </summary>
public sealed record AddressDto(
    Guid Id,
    string Label,
    string RecipientName,
    string Phone,
    string CountryCode,
    string Governorate,
    string City,
    string? District,
    string Line1,
    string? Line2,
    string? Building,
    string? Floor,
    string? Apartment,
    string? PostalCode,
    bool IsDefault,
    DateTimeOffset CreatedAt);

public sealed record ProfileDto(
    Guid Id,
    string Email,
    string DisplayName,
    string? Phone,
    string PreferredLocale,
    string AccountType,
    CustomerProfileDto? Customer,
    BusinessProfileDto? Business,
    DateTimeOffset CreatedAt);

public sealed record NotificationDto(
    Guid Id,
    string Type,
    string TitleAr,
    string TitleEn,
    string BodyAr,
    string BodyEn,
    string? Link,
    bool IsRead,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt);
