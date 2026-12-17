using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Infrastructure.Configuration;

/// <summary>
/// Reads the quotation policy from `Quotations:*` configuration. A missing secret leaves the PDF
/// link closed (503); no default secret exists.
/// </summary>
public sealed class QuotationSettings(IConfiguration configuration) : IQuotationSettings
{
    public int DefaultExpiresInDays =>
        int.TryParse(configuration["Quotations:RequestExpiryDaysDefault"], out var value) && value > 0 ? value : 14;

    public int MaxExpiresInDays =>
        int.TryParse(configuration["Quotations:RequestExpiryDaysMax"], out var value) && value > 0 ? value : 60;

    public int PdfTokenTtlSeconds
    {
        get
        {
            var value = int.TryParse(configuration["Quotations:Pdf:TokenTtlSeconds"], out var parsed) ? parsed : 300;
            return Math.Clamp(value, 1, 300);
        }
    }

    public string PdfSecret => configuration["Quotations:Pdf:Secret"] ?? string.Empty;
}
