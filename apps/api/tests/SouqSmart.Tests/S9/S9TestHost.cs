using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Tests.S6;
using SouqSmart.Tests.S8;

namespace SouqSmart.Tests.S9;

/// <summary>The S8 host plus the quotation port and a fixed PDF secret; the expiry worker is off.</summary>
public class S9TestHost : S8TestHost
{
    public const string PdfSecret = "s9-http-test-secret-not-for-production";

    public InMemoryQuotationStore Quotations { get; }

    public S9TestHost() => Quotations = new InMemoryQuotationStore(Companies, Catalog, Offers, new TestTimeProvider(Clock));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Quotations:Expiry:Enabled"] = "false",
            ["Quotations:Pdf:Secret"] = PdfSecret,
            ["Quotations:Pdf:TokenTtlSeconds"] = "120",
            ["RateLimits:QuotationCreate:Burst"] = "100000",
            ["RateLimits:QuotationOfferWrite:Burst"] = "100000",
            ["RateLimits:QuotationAccept:Burst"] = "100000",
            ["RateLimits:QuotationPdf:Burst"] = "100000",
        }));

        builder.ConfigureTestServices(services => services.AddSingleton<IQuotationStore>(Quotations));
    }
}
