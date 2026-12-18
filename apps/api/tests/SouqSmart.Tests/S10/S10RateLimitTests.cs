using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using SouqSmart.Tests.S9;

namespace SouqSmart.Tests.S10;

/// <summary>A host with one-token S10 rate-limit buckets.</summary>
public sealed class S10RateLimitHost : S10TestHost
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RateLimits:InstallationCreate:Burst"] = "1",
            ["RateLimits:InstallationCreate:TokensPerMinute"] = "1",
            ["RateLimits:InstallationWrite:Burst"] = "1",
            ["RateLimits:InstallationWrite:TokensPerMinute"] = "1",
            ["RateLimits:ConsultationCreate:Burst"] = "1",
            ["RateLimits:ConsultationCreate:TokensPerMinute"] = "1",
            ["RateLimits:ConsultationWrite:Burst"] = "1",
            ["RateLimits:ConsultationWrite:TokensPerMinute"] = "1",
        }));
    }
}

public sealed class S10RateLimitTests
{
    [Fact]
    public async Task Each_s10_bucket_answers_429_after_its_burst()
    {
        using var host = new S10RateLimitHost();
        var (customer, csrf, userId, profileId) = await S10Support.CustomerAsync(host, "s10.limit.customer@example.com");
        await S10Support.ProviderAsync(host, "s10.limit.provider@example.com", "Limit Provider");
        var order = S10Support.SeedDeliveredOrder(host, userId, profileId, Guid.NewGuid());
        var body = S10Support.CreateInstallationBody(order, S10Support.WorkingDate(host));

        // InstallationCreate bucket.
        var created = await S9Http.SendAsync(customer, HttpMethod.Post, "/api/v1/installations", body, csrf);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var createLimited = await S9Http.SendAsync(customer, HttpMethod.Post, "/api/v1/installations", body, csrf);
        createLimited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        createLimited.Headers.RetryAfter.Should().NotBeNull();

        // InstallationWrite bucket (reschedule).
        var (writer, writerCsrf, _, _) = await S10Support.CustomerAsync(host, "s10.limit.writer@example.com");
        var requestId = Guid.NewGuid();
        var writeBody = new { preferredWindows = new[] { S10Support.Window(S10Support.WorkingDate(host)) }, reason = "x" };
        (await S9Http.SendAsync(writer, HttpMethod.Post, $"/api/v1/installations/{requestId}/reschedule", writeBody, writerCsrf))
            .StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
        (await S9Http.SendAsync(writer, HttpMethod.Post, $"/api/v1/installations/{requestId}/reschedule", writeBody, writerCsrf))
            .StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        // ConsultationCreate bucket.
        var (consultant, consultantCsrf, _, _) = await S10Support.CustomerAsync(host, "s10.limit.consultation@example.com");
        var consultationBody = S10Support.CreateConsultationBody();
        (await S9Http.SendAsync(consultant, HttpMethod.Post, "/api/v1/consultations", consultationBody, consultantCsrf))
            .StatusCode.Should().Be(HttpStatusCode.Created);
        (await S9Http.SendAsync(consultant, HttpMethod.Post, "/api/v1/consultations", consultationBody, consultantCsrf))
            .StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        // ConsultationWrite bucket (list).
        var (reader, _, _, _) = await S10Support.CustomerAsync(host, "s10.limit.reader@example.com");
        (await reader.GetAsync("/api/v1/consultations")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await reader.GetAsync("/api/v1/consultations")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }
}
