using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;

namespace SouqSmart.Tests.S5;

/// <summary>
/// The non-credential policies of A5: the two expensive catalog routes, the loose public reads,
/// authenticated writes and the global fallback. Every threshold in these hosts comes from
/// configuration, which is also the proof that the limits are configurable and not literals.
/// </summary>
public sealed class PublicRateLimitingTests
{
    private const string Huge = "100000";

    [Fact]
    public async Task The_third_search_from_one_caller_is_429_with_the_envelope_and_retry_after()
    {
        await using var host = new SearchLimitHost();
        var client = host.CreateBrowser(withOrigin: false);

        (await client.GetAsync("/api/v1/search?q=phone")).StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
        (await client.GetAsync("/api/v1/search?q=phone")).StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);

        var blocked = await client.GetAsync("/api/v1/search?q=phone");

        blocked.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        blocked.Headers.RetryAfter.Should().NotBeNull();
        (await blocked.Content.ReadFromJsonAsync<ErrorResponse>())!.Code.Should().Be(ErrorCodes.RateLimited);
    }

    [Fact]
    public async Task A_different_caller_is_not_affected_by_another_callers_catalog_budget()
    {
        await using var host = new SearchLimitHost();
        var first = host.CreateBrowser(withOrigin: false);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            (await first.GetAsync("/api/v1/search?q=phone")).StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
        }

        (await first.GetAsync("/api/v1/search?q=phone")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        var second = host.CreateBrowser(withOrigin: false);
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/search?q=phone");
        request.Headers.Add("X-Forwarded-For", "203.0.113.77");

        (await second.SendAsync(request)).StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Health_endpoints_never_take_a_rate_limit()
    {
        await using var host = new FallbackLimitHost();
        var client = host.CreateBrowser(withOrigin: false);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            (await client.GetAsync("/api/v1/health")).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // A route with no policy still meets the global fallback, so the health exemption is real.
        (await client.GetAsync("/api/v1/notifications")).StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
        (await client.GetAsync("/api/v1/notifications")).StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
        (await client.GetAsync("/api/v1/notifications")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task An_authenticated_writer_that_exceeds_its_budget_is_refused()
    {
        await using var host = new WriteLimitHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "write-limit@example.com", "Vendor");
        var (company, _) = await host.SeedCompanyAsync("write-limit@example.com");

        (await CompanyTestSupport.SwitchToVendorAsync(client, csrf, company.Id)).StatusCode.Should().Be(HttpStatusCode.OK);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var allowed = await S1TestHost.PostAsJsonAsync(
                client,
                "/api/v1/vendor/brand-requests",
                new { nameAr = $"علامة {attempt}", nameEn = $"Rate brand {attempt}" },
                csrf);

            allowed.StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
        }

        var blocked = await S1TestHost.PostAsJsonAsync(
            client,
            "/api/v1/vendor/brand-requests",
            new { nameAr = "علامة ثالثة", nameEn = "Rate brand three" },
            csrf);

        blocked.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await blocked.Content.ReadFromJsonAsync<ErrorResponse>())!.Code.Should().Be(ErrorCodes.RateLimited);
    }

    private abstract class TightHost : S1TestHost
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);

            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                Limits().Concat(Relaxed()).ToDictionary(pair => pair.Key, pair => (string?)pair.Value)));
        }

        protected abstract Dictionary<string, string> Limits();

        private static Dictionary<string, string> Relaxed() => new()
        {
            ["RateLimits:Ip:Burst"] = Huge,
            ["RateLimits:Account:Burst"] = Huge,
            ["RateLimits:TrustForwardedFor"] = "true",
        };
    }

    private sealed class SearchLimitHost : TightHost
    {
        protected override Dictionary<string, string> Limits() => new()
        {
            ["RateLimits:CatalogSearch:Burst"] = "2",
            ["RateLimits:CatalogSearch:ReplenishmentSeconds"] = "86400",
            ["RateLimits:CatalogSearch:TokensPerMinute"] = "2",
            ["RateLimits:CatalogRead:Burst"] = Huge,
            ["RateLimits:Writes:Burst"] = Huge,
            ["RateLimits:Fallback:Burst"] = Huge,
        };
    }

    private sealed class FallbackLimitHost : TightHost
    {
        protected override Dictionary<string, string> Limits() => new()
        {
            ["RateLimits:Fallback:Burst"] = "2",
            ["RateLimits:Fallback:ReplenishmentSeconds"] = "86400",
            ["RateLimits:Fallback:TokensPerMinute"] = "2",
            ["RateLimits:CatalogRead:Burst"] = Huge,
            ["RateLimits:CatalogSearch:Burst"] = Huge,
            ["RateLimits:Writes:Burst"] = Huge,
        };
    }

    private sealed class WriteLimitHost : S2TestHost
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);

            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimits:Ip:Burst"] = Huge,
                    ["RateLimits:Account:Burst"] = Huge,
                    ["RateLimits:CatalogRead:Burst"] = Huge,
                    ["RateLimits:CatalogSearch:Burst"] = Huge,
                    ["RateLimits:Writes:Burst"] = "2",
                    ["RateLimits:Writes:ReplenishmentSeconds"] = "86400",
                    ["RateLimits:Writes:TokensPerMinute"] = "2",
                    ["RateLimits:Fallback:Burst"] = Huge,
                }));
        }
    }
}
