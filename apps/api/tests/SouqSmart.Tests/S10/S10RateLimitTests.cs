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
            ["RateLimits:InstallationCreate:ReplenishmentSeconds"] = "86400",
            ["RateLimits:InstallationCreate:TokensPerMinute"] = "1",
            ["RateLimits:InstallationWrite:Burst"] = "1",
            ["RateLimits:InstallationWrite:ReplenishmentSeconds"] = "86400",
            ["RateLimits:InstallationWrite:TokensPerMinute"] = "1",
            ["RateLimits:ConsultationCreate:Burst"] = "1",
            ["RateLimits:ConsultationCreate:ReplenishmentSeconds"] = "86400",
            ["RateLimits:ConsultationCreate:TokensPerMinute"] = "1",
            ["RateLimits:ConsultationWrite:Burst"] = "1",
            ["RateLimits:ConsultationWrite:ReplenishmentSeconds"] = "86400",
            ["RateLimits:ConsultationWrite:TokensPerMinute"] = "1",
            ["RateLimits:Writes:Burst"] = "1",
            ["RateLimits:Writes:ReplenishmentSeconds"] = "86400",
            ["RateLimits:Writes:TokensPerMinute"] = "1",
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

    [Fact]
    public async Task Every_s10_route_answers_429_when_its_bucket_is_exhausted()
    {
        using var host = new S10RateLimitHost();
        var (admin, adminCsrf, _) = await S10Support.AdminAsync(host, "s10.rl.admin@example.com");
        var (_, _, _, _) = await S10Support.CustomerAsync(host, "s10.rl.unused@example.com");
        var providerSeed = await S10Support.ProviderAsync(host, "s10.rl.provider@example.com", "Route Limit Provider");
        var missing = Guid.NewGuid();

        async Task AssertLimited(
            HttpClient client, HttpMethod method, string url, object? body, string? csrf, string label)
        {
            var first = await S9Http.SendAsync(client, method, url, body, csrf);
            first.StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests, $"{label}: first call uses the token");
            var second = await S9Http.SendAsync(client, method, url, body, csrf);
            second.StatusCode.Should().Be(HttpStatusCode.TooManyRequests, $"{label}: second call is limited");
            second.Headers.RetryAfter.Should().NotBeNull($"{label}: 429 carries Retry-After");
        }

        // AuthenticatedWrite bucket: 4 list/detail routes.
        var (listCustomer, _, _, _) = await S10Support.CustomerAsync(host, "s10.rl.get.list@example.com");
        await AssertLimited(listCustomer, HttpMethod.Get, "/api/v1/installations", null, null, "GET installations");

        var (detailCustomer, _, _, _) = await S10Support.CustomerAsync(host, "s10.rl.get.detail@example.com");
        await AssertLimited(detailCustomer, HttpMethod.Get, $"/api/v1/installations/{missing}", null, null, "GET installation");

        await AssertLimited(admin, HttpMethod.Get, "/api/v1/admin/installations", null, null, "GET admin installations");

        var listProvider = await S10Support.ProviderAsync(host, "s10.rl.get.provider@example.com", "List Limit Provider");
        await AssertLimited(listProvider.Client, HttpMethod.Get, "/api/v1/provider/installations", null, null, "GET provider installations");

        // InstallationCreate bucket.
        var (createCustomer, createCsrf, createUserId, createProfileId) =
            await S10Support.CustomerAsync(host, "s10.rl.create@example.com");
        var order = S10Support.SeedDeliveredOrder(host, createUserId, createProfileId, Guid.NewGuid());
        await AssertLimited(
            createCustomer, HttpMethod.Post, "/api/v1/installations",
            S10Support.CreateInstallationBody(order, S10Support.WorkingDate(host)), createCsrf, "POST installations");

        // InstallationWrite bucket: reschedule, confirm, assign, start, complete, fail (fresh caller each).
        var (rescheduleCustomer, rescheduleCsrf, _, _) = await S10Support.CustomerAsync(host, "s10.rl.reschedule@example.com");
        await AssertLimited(
            rescheduleCustomer, HttpMethod.Post, $"/api/v1/installations/{missing}/reschedule",
            new { preferredWindows = new[] { S10Support.Window(S10Support.WorkingDate(host)) }, reason = "x" },
            rescheduleCsrf, "POST reschedule");

        var (confirmCustomer, confirmCsrf, _, _) = await S10Support.CustomerAsync(host, "s10.rl.confirm@example.com");
        await AssertLimited(
            confirmCustomer, HttpMethod.Post, $"/api/v1/installations/{missing}/confirm",
            new { satisfied = true }, confirmCsrf, "POST confirm");

        await AssertLimited(
            admin, HttpMethod.Post, $"/api/v1/admin/installations/{missing}/assign",
            new { serviceProviderId = providerSeed.ProviderId }, adminCsrf, "POST assign");

        var startProvider = await S10Support.ProviderAsync(host, "s10.rl.start@example.com", "Start Limit Provider");
        await AssertLimited(
            startProvider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{missing}/start",
            null, startProvider.Csrf, "POST start");

        var completeProvider = await S10Support.ProviderAsync(host, "s10.rl.complete@example.com", "Complete Limit Provider");
        await AssertLimited(
            completeProvider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{missing}/complete",
            new { evidenceFileId = Guid.NewGuid() }, completeProvider.Csrf, "POST complete");

        var failProvider = await S10Support.ProviderAsync(host, "s10.rl.fail@example.com", "Fail Limit Provider");
        await AssertLimited(
            failProvider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{missing}/fail",
            new { reason = "x" }, failProvider.Csrf, "POST fail");

        // ConsultationCreate bucket.
        var (consultCreate, consultCreateCsrf, _, _) = await S10Support.CustomerAsync(host, "s10.rl.cons.create@example.com");
        await AssertLimited(
            consultCreate, HttpMethod.Post, "/api/v1/consultations",
            S10Support.CreateConsultationBody(), consultCreateCsrf, "POST consultations");

        // ConsultationWrite bucket: list and detail.
        var (consultList, _, _, _) = await S10Support.CustomerAsync(host, "s10.rl.cons.list@example.com");
        await AssertLimited(consultList, HttpMethod.Get, "/api/v1/consultations", null, null, "GET consultations");

        var (consultDetail, _, _, _) = await S10Support.CustomerAsync(host, "s10.rl.cons.detail@example.com");
        await AssertLimited(consultDetail, HttpMethod.Get, $"/api/v1/consultations/{missing}", null, null, "GET consultation");
    }
}
