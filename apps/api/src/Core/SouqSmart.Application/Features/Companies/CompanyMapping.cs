using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Features.Companies;

/// <summary>One place that turns a company aggregate into the contract DTOs.</summary>
internal static class CompanyMapping
{
    public static CompanyTypeDto ToDto(this CompanyType type) =>
        new(type.Id, type.Code, type.NameAr, type.NameEn);

    /// <summary>
    /// The EF store loads the type; a store that does not (the in-memory test double) still gets
    /// a well-formed DTO instead of a null reference.
    /// </summary>
    private static CompanyTypeDto TypeOf(Company company) =>
        company.CompanyType is { } type
            ? type.ToDto()
            : new CompanyTypeDto(company.CompanyTypeId, "Unknown", "غير محدد", "Unknown");

    public static CompanySummaryDto ToSummary(
        this Company company,
        IReadOnlyList<string> badges,
        IReadOnlyList<string>? serviceAreas) =>
        new(
            company.Id,
            company.Slug,
            company.DisplayNameAr,
            company.DisplayNameEn,
            null,
            TypeOf(company),
            badges,
            new CompanyRatingDto(company.RatingAverage, company.RatingCount),
            company.IsVerified,
            serviceAreas);

    public static CompanyDetailDto ToDetail(
        this Company company,
        IReadOnlyList<string> badges,
        IReadOnlyList<string> serviceAreas) =>
        new(
            company.Id,
            company.Slug,
            company.DisplayNameAr,
            company.DisplayNameEn,
            company.DescriptionAr,
            company.DescriptionEn,
            null,
            TypeOf(company),
            badges,
            new CompanyRatingDto(company.RatingAverage, company.RatingCount),
            company.IsVerified,
            company.Status.ToString(),
            company.ApprovedAt,
            new CompanyAddressDto(company.AddressGovernorate, company.AddressCity, company.AddressLine1),
            new CompanyContactDto(company.Phone, company.Email, company.Website),
            company.WorkingHours,
            0,
            serviceAreas.Count > 0);

    public static DocumentDto ToDto(this CompanyDocument document) =>
        new(
            document.Id,
            document.DocumentType.ToString(),
            document.FileAssetId,
            document.Status.ToString(),
            document.RejectionReason,
            document.CreatedAt,
            document.ExpiresAt);

    public static AdminCompanyDto ToAdminDto(
        this Company company,
        IReadOnlyList<CompanyDocument> documents)
    {
        var verified = documents.Count(document => document.Status == CompanyDocumentStatus.Verified);
        var present = documents.Count(document => document.IsUsable);

        return new AdminCompanyDto(
            company.Id,
            company.Slug,
            company.DisplayNameAr,
            company.DisplayNameEn,
            TypeOf(company),
            company.Status.ToString(),
            company.IsVerified,
            company.SellingPaused,
            Company.RequiredDocuments.Count,
            Math.Max(verified, Math.Min(present, Company.RequiredDocuments.Count)),
            company.SubmittedAt,
            company.ReviewedAt,
            company.ReviewedBy,
            company.CreatedAt);
    }

    /// <summary>The next action the vendor should take, derived from the state machine (§11).</summary>
    public static string NextActionFor(CompanyStatus status, bool documentsMissing) => status switch
    {
        CompanyStatus.Draft => documentsMissing ? "UploadDocuments" : "SubmitApplication",
        CompanyStatus.ChangesRequested => documentsMissing ? "UploadDocuments" : "SubmitApplication",
        CompanyStatus.PendingReview => "WaitForReview",
        CompanyStatus.Rejected => "ReopenApplication",
        CompanyStatus.Approved => "Sell",
        CompanyStatus.Suspended => "ContactSupport",
        _ => "None",
    };

    public static IReadOnlyList<string> MissingDocumentTypes(IReadOnlyCollection<CompanyDocument> documents) =>
        Company.RequiredDocuments
            .Where(type => documents.All(document => document.DocumentType != type || !document.IsUsable))
            .Select(type => type.ToString())
            .ToArray();
}
