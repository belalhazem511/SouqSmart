using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S6;

/// <summary>The cart write bucket comes from configuration, never from a literal in a handler.</summary>
public sealed class CartRateLimitHost : S6TestHost
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimits:CartWrite:TokensPerMinute"] = "1",
                ["RateLimits:CartWrite:Burst"] = "2",
                ["RateLimits:CartWrite:ReplenishmentSeconds"] = "86400",
                ["RateLimits:Fallback:Burst"] = "100000",
            }));
    }
}

public sealed class CartRateLimitTests : IClassFixture<CartRateLimitHost>
{
    private readonly CartRateLimitHost _host;

    public CartRateLimitTests(CartRateLimitHost host) => _host = host;

    [Fact]
    public async Task A_guest_cannot_write_the_cart_without_a_limit()
    {
        var guest = _host.CreateBrowser(withOrigin: false);
        HttpResponseMessage? rejected = null;

        for (var attempt = 0; attempt < 6 && rejected is null; attempt++)
        {
            var response = await S4TestSupport.PostAsync(
                guest, "/api/v1/cart/items", new { offerId = Guid.NewGuid(), quantity = 1 });

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                rejected = response;
            }
        }

        rejected.Should().NotBeNull("the configured burst is two requests");
        rejected!.Headers.RetryAfter.Should().NotBeNull();
        (await S4TestSupport.ErrorOf(rejected)).Code.Should().Be(ErrorCodes.RateLimited);
    }
}
