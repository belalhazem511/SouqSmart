namespace SouqSmart.Application.Common.Abstractions;

/// <summary>Quotation policy that is configuration, never a hardcoded constant (OD-33).</summary>
public interface IQuotationSettings
{
    /// <summary>Default lifetime of a submitted request in days (OD-33 default).</summary>
    int DefaultExpiresInDays { get; }

    /// <summary>Maximum lifetime a caller may ask for.</summary>
    int MaxExpiresInDays { get; }

    /// <summary>Lifetime of a signed PDF download URL in seconds (contract: at most 300).</summary>
    int PdfTokenTtlSeconds { get; }

    /// <summary>HMAC secret for signed PDF URLs. Empty means the PDF link fails closed (503).</summary>
    string PdfSecret { get; }
}
