using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Tests.S7;

namespace SouqSmart.Tests.S8;

/// <summary>The S7 host plus the finance port, so S8 handlers run through the real MediatR pipeline.</summary>
public class S8TestHost : S7TestHost
{
    public InMemoryFinanceStore Finance { get; }

    public S8TestHost() => Finance = new InMemoryFinanceStore(Orders);

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services => services.AddSingleton<IFinanceStore>(Finance));
    }
}
