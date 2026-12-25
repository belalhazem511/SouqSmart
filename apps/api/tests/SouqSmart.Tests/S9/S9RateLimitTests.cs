using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using SouqSmart.Tests.S2;

namespace SouqSmart.Tests.S9;

/// <summary>A host with one-token quotation buckets, to prove each configured bucket answers 429.</summary>
public sealed class S9RateLimitHost : S9TestHost
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RateLimits:QuotationCreate:Burst"] = "1",
            ["RateLimits:QuotationCreate:ReplenishmentSeconds"] = "86400",
            ["RateLimits:QuotationCreate:TokensPerMinute"] = "1",
            ["RateLimits:QuotationOfferWrite:Burst"] = "1",
            ["RateLimits:QuotationOfferWrite:ReplenishmentSeconds"] = "86400",
            ["RateLimits:QuotationOfferWrite:TokensPerMinute"] = "1",
            ["RateLimits:QuotationAccept:Burst"] = "1",
            ["RateLimits:QuotationAccept:ReplenishmentSeconds"] = "86400",
            ["RateLimits:QuotationAccept:TokensPerMinute"] = "1",
            ["RateLimits:QuotationPdf:Burst"] = "1",
            ["RateLimits:QuotationPdf:ReplenishmentSeconds"] = "86400",
            ["RateLimits:QuotationPdf:TokensPerMinute"] = "1",
        }));
    }
}

public sealed class S9RateLimitTests
{
    [Fact]
    public async Task Each_quotation_bucket_answers_429_after_its_burst()
    {
        using var host = new S9RateLimitHost();
        var (propertyType, roomType, category) = S9Support.SeedReferenceData(host);

        // Create bucket.
        var (customer, csrf) = await S9Support.CustomerAsync(host, "s9.limit.create@example.com");
        var body = S9Support.CreateBody(propertyType.Id, roomType.Id, category.Id);
        (await S9Http.SendAsync(customer, HttpMethod.Post, "/api/v1/quotations", body, csrf)).StatusCode
            .Should().Be(HttpStatusCode.Created);
        var createLimited = await S9Http.SendAsync(customer, HttpMethod.Post, "/api/v1/quotations", body, csrf);
        createLimited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        createLimited.Headers.RetryAfter.Should().NotBeNull();

        // Vendor offer write bucket.
        var (vendor, vendorCsrf) = await S9Support.VendorAsync(host, "s9.limit.vendor@example.com", "Limit Vendor");
        var offerBody = new { quotationRequestId = Guid.NewGuid(), items = Array.Empty<object>(), validUntil = host.Clock.UtcNow.AddDays(1) };
        (await S9Http.SendAsync(vendor, HttpMethod.Post, "/api/v1/vendor/quotation-offers", offerBody, vendorCsrf)).StatusCode
            .Should().NotBe(HttpStatusCode.TooManyRequests);
        (await S9Http.SendAsync(vendor, HttpMethod.Post, "/api/v1/vendor/quotation-offers", offerBody, vendorCsrf)).StatusCode
            .Should().Be(HttpStatusCode.TooManyRequests);

        // Accept bucket.
        var (accepter, accepterCsrf) = await S9Support.CustomerAsync(host, "s9.limit.accept@example.com");
        var acceptBody = new { offerId = Guid.NewGuid(), offerVersion = 1, acceptTerms = true };
        (await S9Http.SendAsync(accepter, HttpMethod.Post, $"/api/v1/quotations/{Guid.NewGuid()}/accept-offer", acceptBody, accepterCsrf, idempotencyKey: "k1"))
            .StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
        (await S9Http.SendAsync(accepter, HttpMethod.Post, $"/api/v1/quotations/{Guid.NewGuid()}/accept-offer", acceptBody, accepterCsrf, idempotencyKey: "k2"))
            .StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        // PDF bucket.
        var (reader, _) = await S9Support.CustomerAsync(host, "s9.limit.pdf@example.com");
        (await reader.GetAsync($"/api/v1/quotation-offers/{Guid.NewGuid()}/pdf")).StatusCode
            .Should().NotBe(HttpStatusCode.TooManyRequests);
        (await reader.GetAsync($"/api/v1/quotation-offers/{Guid.NewGuid()}/pdf")).StatusCode
            .Should().Be(HttpStatusCode.TooManyRequests);
    }
}
