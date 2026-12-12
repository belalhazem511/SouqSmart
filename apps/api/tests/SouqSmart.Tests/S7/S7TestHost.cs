using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Tests.S6;

namespace SouqSmart.Tests.S7;

public sealed class S7TestHost : S6TestHost
{
    public InMemoryOrderStore Orders { get; }

    public S7TestHost()
    {
        Orders = new InMemoryOrderStore(Shopping);
    }

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IOrderStore>(Orders);
        });
    }

    public void SeedShippingRate(string governorate = "Cairo", string city = "Cairo", decimal baseFee = 10m)
    {
        Orders.ShippingRates.Add(ShippingRate.Create(
            governorate, city, ShippingMethod.Standard, baseFee, 0m, null, 1, 3, Clock.UtcNow));
    }
}