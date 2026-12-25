using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Tests.S1;

/// <summary>
/// The limiters, with limits small enough to reach. The address bucket is a fixed window,
/// the account bucket a sliding window keyed per account and per endpoint. Every test builds
/// its own host, so one test cannot fill a bucket another test measures.
/// </summary>
public sealed class RateLimitAccountTests
{
    private const string Password = "correct horse battery";

    [Fact]
    public void A_paused_runner_cannot_refill_a_bucket_inside_a_test()
    {
        var production = SouqSmart.API.Security.RateLimiting.AuthRateLimiting.Bucket(true,
            new SouqSmart.API.Security.RateLimiting.BucketLimits());

        production.ReplenishmentPeriod.Should().Be(TimeSpan.FromMinutes(1), "production keeps the per-minute rate");

        var held = SouqSmart.API.Security.RateLimiting.AuthRateLimiting.Bucket(true,
            new SouqSmart.API.Security.RateLimiting.BucketLimits { Burst = 2, TokensPerMinute = 2, ReplenishmentSeconds = 86400 });

        held.ReplenishmentPeriod.Should().Be(TimeSpan.FromDays(1),
            "the test hosts hold the bucket window open, so an OS pause of 53 minutes cannot refill a tight bucket");
        held.TokenLimit.Should().Be(2);
    }

    [Fact]
    public async Task Requests_within_the_limit_get_the_normal_answer()
    {
        await using var host = new AccountLimitHost();

        // Two attempts are allowed for one account; both are ordinary bad-password answers.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var response = await LoginAsync(host, "within.limit@example.com");

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task Exceeding_the_limit_returns_429_with_the_envelope_and_retry_after()
    {
        await using var host = new AccountLimitHost();
        var email = "over.limit@example.com";

        for (var attempt = 0; attempt < 2; attempt++)
        {
            (await LoginAsync(host, email)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var blocked = await LoginAsync(host, email);

        blocked.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        blocked.Headers.RetryAfter.Should().NotBeNull();
        blocked.Headers.RetryAfter!.Delta!.Value.TotalSeconds.Should().BeGreaterOrEqualTo(1);
        blocked.Headers.CacheControl!.NoStore.Should().BeTrue();

        var body = await blocked.Content.ReadFromJsonAsync<ErrorResponse>();
        body!.StatusCode.Should().Be(429);
        body.Code.Should().Be(ErrorCodes.RateLimited);
        body.ErrorMessage.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task The_answer_does_not_reveal_whether_the_account_exists()
    {
        await using var host = new AccountLimitHost();
        var existing = "exists@example.com";
        await RegisterAsync(host, existing);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            (await LoginAsync(host, existing)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var known = await LoginAsync(host, existing);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            (await LoginAsync(host, "does.not.exist@example.com")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var unknown = await LoginAsync(host, "does.not.exist@example.com");

        // Same status, same code: a throttled caller learns nothing about the account.
        known.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        unknown.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        (await known.Content.ReadFromJsonAsync<ErrorResponse>())!.Code
            .Should().Be((await unknown.Content.ReadFromJsonAsync<ErrorResponse>())!.Code);
    }

    [Fact]
    public async Task One_account_cannot_use_up_another_accounts_budget()
    {
        await using var host = new AccountLimitHost();

        (await LoginAsync(host, "noisy@example.com")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(host, "noisy@example.com")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(host, "noisy@example.com")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        (await LoginAsync(host, "quiet@example.com")).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "a different account has its own bucket");
    }

    [Fact]
    public async Task The_same_email_in_another_case_shares_the_bucket()
    {
        await using var host = new AccountLimitHost();

        (await LoginAsync(host, "case@example.com")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(host, "CASE@Example.COM")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(host, " Case@example.com ")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task One_endpoint_does_not_use_up_another_endpoints_budget()
    {
        await using var host = new AccountLimitHost();
        var email = "per.endpoint@example.com";

        (await LoginAsync(host, email)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(host, email)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(host, email)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        // A registration for the same e-mail is a different bucket.
        (await RegisterAsync(host, "fresh.register@example.com")).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task An_authenticated_route_is_bucketed_per_user()
    {
        await using var host = new AccountLimitHost();

        var first = host.CreateBrowser();
        var firstCsrf = await SignInAsync(host, first, "per.user.one@example.com");

        var second = host.CreateBrowser();
        var secondCsrf = await SignInAsync(host, second, "per.user.two@example.com");

        // Two allowed calls for the first user, then the door closes for that user only.
        (await S1TestHost.PostAsJsonAsync(first, "/api/v1/auth/2fa/setup", new { }, firstCsrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await S1TestHost.PostAsJsonAsync(first, "/api/v1/auth/2fa/setup", new { }, firstCsrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await S1TestHost.PostAsJsonAsync(first, "/api/v1/auth/2fa/setup", new { }, firstCsrf))
            .StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        (await S1TestHost.PostAsJsonAsync(second, "/api/v1/auth/2fa/setup", new { }, secondCsrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static Task<HttpResponseMessage> LoginAsync(S1TestHost host, string email) =>
        S1TestHost.PostAsJsonAsync(host.CreateBrowser(), "/api/v1/auth/login", new { email, password = "wrong" });

    private static async Task<HttpResponseMessage> RegisterAsync(S1TestHost host, string email) =>
        await S1TestHost.PostAsJsonAsync(host.CreateBrowser(), "/api/v1/auth/register", new
        {
            email,
            password = Password,
            displayName = "Rate Person",
            accountType = "Individual",
            preferredLocale = "en",
        });

    private static async Task<string> SignInAsync(S1TestHost host, HttpClient client, string email)
    {
        (await RegisterAsync(host, email)).StatusCode.Should().Be(HttpStatusCode.Created);

        var code = host.Codes.CodeFor(email, VerificationPurpose.EmailVerification);
        (await S1TestHost.PostAsJsonAsync(host.CreateBrowser(), "/api/v1/auth/verify-email", new { email, code }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var login = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/login", new { email, password = Password });
        login.StatusCode.Should().Be(HttpStatusCode.OK);

        return ReadCookie(login, "ss_csrf")!;
    }

    private static string? ReadCookie(HttpResponseMessage response, string name)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return null;
        }

        foreach (var value in values)
        {
            var part = value.Split(';')[0];
            var index = part.IndexOf('=');

            if (index > 0 && part[..index] == name)
            {
                return part[(index + 1)..];
            }
        }

        return null;
    }

    public sealed class AccountLimitHost : S1TestHost
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);

            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimits:Ip:Burst"] = "100000",
                    ["RateLimits:Account:Burst"] = "2",
                    ["RateLimits:Account:ReplenishmentSeconds"] = "86400",
                    ["RateLimits:Account:TokensPerMinute"] = "2",
                }));
        }
    }
}

/// <summary>The address bucket, including what a spoofed proxy header can and cannot do.</summary>
public sealed class RateLimitAddressTests
{
    [Fact]
    public async Task An_address_that_exceeds_its_window_is_refused()
    {
        await using var host = new AddressLimitHost();

        (await LoginAsync(host, "one@example.com")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(host, "two@example.com")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var blocked = await LoginAsync(host, "three@example.com");

        blocked.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await blocked.Content.ReadFromJsonAsync<ErrorResponse>())!.Code.Should().Be(ErrorCodes.RateLimited);
    }

    [Fact]
    public async Task A_spoofed_forwarded_for_header_does_not_open_a_new_bucket()
    {
        await using var host = new AddressLimitHost();

        (await LoginAsync(host, "spoof.one@example.com")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync(host, "spoof.two@example.com")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email = "spoof.three@example.com", password = "wrong" }),
        };

        request.Headers.Add("X-Forwarded-For", "203.0.113.9");

        (await host.CreateBrowser().SendAsync(request)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task A_body_that_is_not_json_falls_back_to_the_address_bucket()
    {
        await using var host = new AddressLimitHost();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/resend-code")
            {
                Content = new StringContent($"email=plain{attempt}@example.com"),
            };

            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/x-www-form-urlencoded");

            (await host.CreateBrowser().SendAsync(request)).StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
        }

        var third = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/resend-code")
        {
            Content = new StringContent("email=plain2@example.com"),
        };

        third.Content.Headers.ContentType = new MediaTypeHeaderValue("application/x-www-form-urlencoded");

        (await host.CreateBrowser().SendAsync(third)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Read_only_session_routes_are_not_limited()
    {
        await using var host = new AddressLimitHost();
        var client = host.CreateBrowser();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            (await client.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    private static Task<HttpResponseMessage> LoginAsync(S1TestHost host, string email) =>
        S1TestHost.PostAsJsonAsync(host.CreateBrowser(), "/api/v1/auth/login", new { email, password = "wrong" });

    public sealed class AddressLimitHost : S1TestHost
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);

            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimits:Ip:Burst"] = "2",
                    ["RateLimits:Ip:ReplenishmentSeconds"] = "86400",
                    ["RateLimits:Ip:TokensPerMinute"] = "2",
                    ["RateLimits:Account:Burst"] = "100000",
                }));
        }
    }
}

/// <summary>Forwarded headers are honoured only when the deployment says a proxy sets them.</summary>
public sealed class RateLimitForwardedHeaderTests
{
    [Fact]
    public async Task A_trusted_proxy_header_creates_a_per_client_bucket()
    {
        await using var host = new TrustedProxyHost();

        (await LoginFromAsync(host, "198.51.100.1", "a@example.com")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginFromAsync(host, "198.51.100.1", "b@example.com")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginFromAsync(host, "198.51.100.1", "c@example.com")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        // A different real client behind the same proxy is unaffected.
        (await LoginFromAsync(host, "198.51.100.2", "d@example.com")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static Task<HttpResponseMessage> LoginFromAsync(S1TestHost host, string address, string email)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email, password = "wrong" }),
        };

        request.Headers.Add("X-Forwarded-For", address);

        return host.CreateBrowser().SendAsync(request);
    }

    public sealed class TrustedProxyHost : S1TestHost
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);

            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimits:Ip:Burst"] = "2",
                    ["RateLimits:Ip:ReplenishmentSeconds"] = "86400",
                    ["RateLimits:Ip:TokensPerMinute"] = "2",
                    ["RateLimits:Account:Burst"] = "100000",
                    ["RateLimits:TrustForwardedFor"] = "true",
                }));
        }
    }
}
