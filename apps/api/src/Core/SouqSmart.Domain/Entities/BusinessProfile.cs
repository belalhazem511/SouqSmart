namespace SouqSmart.Domain.Entities;

/// <summary>
/// Business buyer profile. Column names follow Phase 1 (`LegalName*`, `TaxRegistrationNumber`);
/// the API exposes them as `companyNameAr`/`companyNameEn`/`taxId`.
/// </summary>
public sealed class BusinessProfile : AuditableEntity
{
    private BusinessProfile()
    {
    }

    public Guid CustomerProfileId { get; private set; }

    public string LegalNameAr { get; private set; } = null!;

    public string LegalNameEn { get; private set; } = null!;

    public string? TaxRegistrationNumber { get; private set; }

    public string? CommercialRegisterNumber { get; private set; }

    public string? Industry { get; private set; }

    public string VerificationStatus { get; private set; } = "Unverified";

    public static BusinessProfile Create(
        Guid customerProfileId,
        string legalNameAr,
        string legalNameEn,
        string? taxNumber,
        string? industry,
        DateTimeOffset now) => new()
    {
        CustomerProfileId = customerProfileId,
        LegalNameAr = legalNameAr.Trim(),
        LegalNameEn = legalNameEn.Trim(),
        TaxRegistrationNumber = Normalize(taxNumber),
        Industry = Normalize(industry),
        VerificationStatus = "Unverified",
        CreatedAt = now,
    };

    public void Update(string legalNameAr, string legalNameEn, string? taxNumber, string? industry, DateTimeOffset now)
    {
        LegalNameAr = legalNameAr.Trim();
        LegalNameEn = legalNameEn.Trim();
        TaxRegistrationNumber = Normalize(taxNumber);
        Industry = Normalize(industry);
        MarkUpdated(now);
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
