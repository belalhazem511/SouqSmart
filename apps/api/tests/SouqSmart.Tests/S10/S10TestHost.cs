using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Tests.S6;
using SouqSmart.Tests.S9;

namespace SouqSmart.Tests.S10;

/// <summary>
/// The S9 host plus the installation and consultation ports. The consultation expiry worker is
/// off, and the S10 rate-limit buckets are raised unless a dedicated test host lowers them.
/// </summary>
public class S10TestHost : S9TestHost
{
    public InMemoryInstallationStore Installations { get; }

    public InMemoryConsultationStore Consultations { get; }

    public S10TestHost()
    {
        Installations = new InMemoryInstallationStore(Identity, Accounts, Orders, Companies, new TestTimeProvider(Clock));
        Consultations = new InMemoryConsultationStore(Identity, new TestTimeProvider(Clock));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Consultations:Expiry:Enabled"] = "false",
            ["Consultations:Channels:Phone"] = "true",
            ["Consultations:Channels:Video"] = "false",
            ["Consultations:Channels:InPerson"] = "false",
            ["Consultations:Paid:Enabled"] = "false",
            ["Consultations:Paid:PricingApproved"] = "false",
            ["RateLimits:InstallationCreate:Burst"] = "100000",
            ["RateLimits:InstallationWrite:Burst"] = "100000",
            ["RateLimits:ConsultationCreate:Burst"] = "100000",
            ["RateLimits:ConsultationWrite:Burst"] = "100000",
        }));

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IInstallationStore>(Installations);
            services.AddSingleton<IConsultationStore>(Consultations);
        });
    }
}

/// <summary>A host where a paid consultation is offered without an approved pricing policy.</summary>
public sealed class S10PaidConsultationHost : S10TestHost
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Consultations:Paid:Enabled"] = "true",
            ["Consultations:Paid:PricingApproved"] = "false",
        }));
    }
}
