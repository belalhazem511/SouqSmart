using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Features.Orders;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S7;

/// <summary>Checkout and order writes each have their own configured bucket (S7).</summary>
public sealed class S7RateLimitHost : S7TestHost
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimits:Checkout:TokensPerMinute"] = "1",
                ["RateLimits:Checkout:Burst"] = "2",
                ["RateLimits:Checkout:ReplenishmentSeconds"] = "86400",
                ["RateLimits:OrderWrite:TokensPerMinute"] = "1",
                ["RateLimits:OrderWrite:Burst"] = "2",
                ["RateLimits:OrderWrite:ReplenishmentSeconds"] = "86400",
                ["RateLimits:Fallback:Burst"] = "100000",
            }));
    }
}

public sealed class S7RateLimitTests : IClassFixture<S7RateLimitHost>
{
    private readonly S7RateLimitHost _host;

    public S7RateLimitTests(S7RateLimitHost host) => _host = host;

    private static string Unique(string prefix) => $"{prefix}.{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Checkout_confirm_throttles_the_fourth_request_and_leaves_another_caller_alone()
    {
        var (vendor, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("s7.rate.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 25m, 10, "Rate phone", $"RATE-{Guid.NewGuid():N}"[..16]);
        _host.SeedShippingRate();

        var (client, csrf) = await _host.CustomerAsync(Unique("s7.rate.buyer"));
        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var rejected = await SendConfirmUntilLimitedAsync(client, csrf, "rate-key");

        rejected.Should().NotBeNull("the configured checkout burst is two requests");
        rejected!.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        rejected.Headers.RetryAfter.Should().NotBeNull();
        (await S4TestSupport.ErrorOf(rejected)).Code.Should().Be(ErrorCodes.RateLimited);

        var (other, otherCsrf) = await _host.CustomerAsync(Unique("s7.rate.other"));
        var unaffected = await PostAsync(
            other,
            "/api/v1/checkout/confirm",
            new { paymentMethod = "Cod", expectedGrandTotal = 25m },
            otherCsrf,
            "other-key");

        unaffected.StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests, "a bucket belongs to one caller");
    }

    [Fact]
    public async Task Order_cancel_throttles_repeated_writes()
    {
        var (vendor, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("s7.rate2.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 25m, 10, "Rate phone 2", $"RATE2-{Guid.NewGuid():N}"[..16]);
        _host.SeedShippingRate();

        var (client, csrf) = await _host.CustomerAsync(Unique("s7.rate2.buyer"));
        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var confirmed = await PostAsync(
            client,
            "/api/v1/checkout/confirm",
            new { paymentMethod = "Cod", expectedGrandTotal = 25m },
            csrf,
            "order-write-key");
        confirmed.StatusCode.Should().Be(HttpStatusCode.OK);
        var order = await S4TestSupport.ReadAsync<CheckoutConfirmationDto>(confirmed);

        HttpResponseMessage? rejected = null;
        for (var attempt = 0; attempt < 6 && rejected is null; attempt++)
        {
            var response = await S1TestHost.PostAsJsonAsync(
                client,
                $"/api/v1/orders/{order.OrderId}/cancel",
                new { reason = "ChangedMind" },
                csrf);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                rejected = response;
            }
        }

        rejected.Should().NotBeNull("the configured order-write burst is two requests");
        rejected!.Headers.RetryAfter.Should().NotBeNull();
        (await S4TestSupport.ErrorOf(rejected)).Code.Should().Be(ErrorCodes.RateLimited);
    }

    [Fact]
    public async Task Checkout_validate_and_shipping_options_use_the_checkout_bucket()
    {
        var (client, csrf) = await _host.CustomerAsync(Unique("s7.rate3.buyer"));

        var validate = await SendUntilLimitedAsync(
            client, "/api/v1/checkout/validate", new { }, csrf);
        validate.Should().NotBeNull("validate carries the checkout policy");
        (await S4TestSupport.ErrorOf(validate!)).Code.Should().Be(ErrorCodes.RateLimited);

        var (other, otherCsrf) = await _host.CustomerAsync(Unique("s7.rate3.other"));
        var options = await SendUntilLimitedAsync(
            other, "/api/v1/checkout/shipping-options", new { }, otherCsrf);
        options.Should().NotBeNull("shipping options carry the checkout policy");
        (await S4TestSupport.ErrorOf(options!)).Code.Should().Be(ErrorCodes.RateLimited);
    }

    [Fact]
    public async Task Vendor_order_status_writes_use_the_order_write_bucket()
    {
        var (vendorClient, vendorCsrf, company, _) = await S4TestSupport.VendorAsync(
            _host, Unique("s7.rate4.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 25m, 5, "Rate phone 4", $"RATE4-{Guid.NewGuid():N}"[..16]);
        _host.SeedShippingRate();

        var (client, csrf) = await _host.CustomerAsync(Unique("s7.rate4.buyer"));
        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmed = await PostAsync(
            client,
            "/api/v1/checkout/confirm",
            new { paymentMethod = "Cod", expectedGrandTotal = 25m },
            csrf,
            "vendor-write-key");
        confirmed.StatusCode.Should().Be(HttpStatusCode.OK);
        var order = await S4TestSupport.ReadAsync<CheckoutConfirmationDto>(confirmed);

        HttpResponseMessage? rejected = null;
        for (var attempt = 0; attempt < 6 && rejected is null; attempt++)
        {
            var request = new HttpRequestMessage(
                HttpMethod.Patch,
                $"/api/v1/vendor/orders/{order.VendorOrders.Single().Id}/status")
            {
                Content = JsonContent.Create(new { status = "Processing", reason = "rate" }),
            };
            request.Headers.Add("X-CSRF-TOKEN", vendorCsrf);

            var response = await vendorClient.SendAsync(request);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                rejected = response;
            }
        }

        rejected.Should().NotBeNull("the vendor status route carries the order-write policy");
        (await S4TestSupport.ErrorOf(rejected!)).Code.Should().Be(ErrorCodes.RateLimited);
    }

    private static async Task<HttpResponseMessage?> SendUntilLimitedAsync<T>(
        HttpClient client,
        string url,
        T body,
        string csrf)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var response = await S1TestHost.PostAsJsonAsync(client, url, body, csrf);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return response;
            }
        }

        return null;
    }

    private static async Task<HttpResponseMessage?> SendConfirmUntilLimitedAsync(
        HttpClient client,
        string csrf,
        string key)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var response = await PostAsync(
                client,
                "/api/v1/checkout/confirm",
                new { paymentMethod = "Cod", expectedGrandTotal = 25m },
                csrf,
                key);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return response;
            }
        }

        return null;
    }

    private static async Task<HttpResponseMessage> PostAsync<T>(
        HttpClient client,
        string url,
        T body,
        string csrf,
        string idempotencyKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf);
        request.Headers.Add("Idempotency-Key", idempotencyKey);

        return await client.SendAsync(request);
    }
}
