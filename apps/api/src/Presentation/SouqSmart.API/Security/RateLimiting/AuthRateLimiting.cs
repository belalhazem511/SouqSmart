using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Localization;

namespace SouqSmart.API.Security.RateLimiting;

public static partial class RateLimitPolicies
{
    /// <summary>Sliding window per authenticated user, per e-mail in the body, else per address.</summary>
    public const string Account = "auth-account";
}

/// <summary>
/// Token bucket, as `02-api-contract.md` §9 fixes it: 5 requests per minute with a burst of 10,
/// applied per address and per account. Limits live in configuration, never in a handler.
/// </summary>
public sealed class BucketLimits
{
    public int TokensPerMinute { get; set; } = 5;

    public int Burst { get; set; } = 10;

    /// <summary>
    /// How long one replenishment step takes. The production value is one minute (the per-minute rate).
    /// A test host sets it to a day so a paused or slow runner cannot refill a bucket between requests.
    /// </summary>
    public int ReplenishmentSeconds { get; set; } = 60;
}

public sealed class RateLimitOptions
{
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Off by default: a client cannot move itself to a fresh bucket by sending `X-Forwarded-For`.
    /// Turn on only behind a proxy that overwrites the header.
    /// </summary>
    public bool TrustForwardedFor { get; set; }

    public BucketLimits Ip { get; set; } = new();

    public BucketLimits Account { get; set; } = new();

    /// <summary>Anonymous catalog reads: browse, detail, variants, categories, brands.</summary>
    public BucketLimits CatalogRead { get; set; } = new() { TokensPerMinute = 300, Burst = 600 };

    /// <summary>The two routes that cost the most: `/search` and `/products/compare`.</summary>
    public BucketLimits CatalogSearch { get; set; } = new() { TokensPerMinute = 60, Burst = 120 };

    /// <summary>Authenticated writes, per user (vendor catalog writes and imports included).</summary>
    public BucketLimits Writes { get; set; } = new() { TokensPerMinute = 120, Burst = 240 };

    /// <summary>Cart and wishlist writes: frequent by nature, but not unbounded (S6).</summary>
    public BucketLimits CartWrite { get; set; } = new() { TokensPerMinute = 30, Burst = 60 };

    /// <summary>Coupon attempts are tighter: a code is a small secret and guessing is cheap.</summary>
    public BucketLimits CouponApply { get; set; } = new() { TokensPerMinute = 10, Burst = 20 };

    /// <summary>Checkout confirmation: heavier than a cart write, idempotent by key.</summary>
    public BucketLimits Checkout { get; set; } = new() { TokensPerMinute = 20, Burst = 40 };

    /// <summary>Order and vendor-order writes (cancel, status update).</summary>
    public BucketLimits OrderWrite { get; set; } = new() { TokensPerMinute = 30, Burst = 60 };

    /// <summary>Payment writes: initiate, retry, proof and the admin confirmation (S8).</summary>
    public BucketLimits PaymentWrite { get; set; } = new() { TokensPerMinute = 20, Burst = 40 };

    /// <summary>
    /// Payment webhooks, keyed by the provider and the caller address: 60/min per the recorded policy.
    /// The bucket is per provider, so one noisy integration cannot throttle another.
    /// </summary>
    public BucketLimits Webhook { get; set; } = new() { TokensPerMinute = 60, Burst = 60 };

    /// <summary>Quotation creation: creating requests is cheap but not unbounded.</summary>
    public BucketLimits QuotationCreate { get; set; } = new() { TokensPerMinute = 10, Burst = 20 };

    /// <summary>Vendor quotation offer writes: draft edit, submit, revision, withdraw.</summary>
    public BucketLimits QuotationOfferWrite { get; set; } = new() { TokensPerMinute = 30, Burst = 60 };

    /// <summary>Accepting an offer creates an order: as tight as checkout.</summary>
    public BucketLimits QuotationAccept { get; set; } = new() { TokensPerMinute = 10, Burst = 20 };

    /// <summary>Quotation PDF link and stream requests.</summary>
    public BucketLimits QuotationPdf { get; set; } = new() { TokensPerMinute = 60, Burst = 120 };

    /// <summary>Installation request creation: scheduled visits are scarce operational capacity.</summary>
    public BucketLimits InstallationCreate { get; set; } = new() { TokensPerMinute = 10, Burst = 20 };

    /// <summary>Installation reschedule, confirmation and provider transitions.</summary>
    public BucketLimits InstallationWrite { get; set; } = new() { TokensPerMinute = 30, Burst = 60 };

    /// <summary>Support ticket creation (abuse protection, S11).</summary>
    public BucketLimits SupportTicketCreate { get; set; } = new() { TokensPerMinute = 5, Burst = 10 };

    /// <summary>Message posting in conversations (abuse protection, S11).</summary>
    public BucketLimits MessageWrite { get; set; } = new() { TokensPerMinute = 30, Burst = 60 };

    /// <summary>Consultation request creation.</summary>
    public BucketLimits ConsultationCreate { get; set; } = new() { TokensPerMinute = 10, Burst = 20 };

    /// <summary>Consultation reads and writes beyond creation.</summary>
    public BucketLimits ConsultationWrite { get; set; } = new() { TokensPerMinute = 30, Burst = 60 };

    /// <summary>The catch-all bucket, looser than every named policy.</summary>
    public BucketLimits Fallback { get; set; } = new() { TokensPerMinute = 600, Burst = 1200 };
}

/// <summary>
/// The authentication limiters, built on the framework limiter: no package and no shared store.
/// The address bucket runs in <see cref="AuthIpRateLimitMiddleware"/>, the account bucket as
/// endpoint metadata. A throttled caller always gets the same answer, whether or not the
/// account exists, so the limiter adds no enumeration signal.
/// </summary>
public static class AuthRateLimiting
{
    private const int DisabledPermitLimit = 1_000_000;

    public static TokenBucketRateLimiterOptions Bucket(bool enabled, BucketLimits buckets) => new()
    {
        TokenLimit = enabled ? buckets.Burst : DisabledPermitLimit,
        TokensPerPeriod = enabled ? Math.Max(1, buckets.TokensPerMinute) : DisabledPermitLimit,
        ReplenishmentPeriod = TimeSpan.FromSeconds(Math.Max(1, buckets.ReplenishmentSeconds)),
        QueueLimit = 0,
        AutoReplenishment = true,
    };

    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RateLimitOptions>(configuration.GetSection("RateLimits"));

        services.AddSingleton(provider =>
        {
            var limits = provider.GetRequiredService<IOptions<RateLimitOptions>>().Value;

            return PartitionedRateLimiter.Create<string, string>(
                key => RateLimitPartition.GetTokenBucketLimiter(key, _ => Bucket(limits.Enabled, limits.Ip)),
                StringComparer.Ordinal);
        });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy<string>(RateLimitPolicies.Account, context =>
            {
                var limits = context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;

                return RateLimitPartition.GetTokenBucketLimiter(
                    PartitionKeyForAccount(context, limits.TrustForwardedFor),
                    _ => Bucket(limits.Enabled, limits.Account));
            });

            options.OnRejected = async (context, cancellationToken) =>
            {
                var retryAfterSeconds = 60;

                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
                }

                await WriteRejectionAsync(context.HttpContext, retryAfterSeconds, cancellationToken);
            };
        });

        return services;
    }

    /// <summary>The one 429 body. No account, code or remaining-quota detail leaks into it.</summary>
    public static async Task WriteRejectionAsync(HttpContext context, int retryAfterSeconds, CancellationToken cancellationToken)
    {
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.Headers.RetryAfter = retryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        context.Response.Headers.CacheControl = "no-store";

        var locale = ErrorMessages.ResolveLocale(context.Request.Headers.AcceptLanguage.FirstOrDefault());

        var body = new ErrorResponse
        {
            StatusCode = StatusCodes.Status429TooManyRequests,
            Code = ErrorCodes.RateLimited,
            ErrorMessage = ErrorMessages.Get(ErrorCodes.RateLimited, locale),
        };

        await context.Response.WriteAsJsonAsync(body, cancellationToken);
    }

    /// <summary>Client address, hashed so no address is kept in memory.</summary>
    internal static string PartitionKeyForAddress(HttpContext context, bool trustForwardedFor)
    {
        var address = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        if (trustForwardedFor
            && context.Request.Headers.TryGetValue("X-Forwarded-For", out var forwarded)
            && forwarded.ToString().Split(',').FirstOrDefault() is { Length: > 0 } first)
        {
            address = first.Trim();
        }

        return "ip:" + Hash(address);
    }

    /// <summary>
    /// An authenticated caller is bucketed by its session user id. An anonymous caller is
    /// bucketed by the e-mail it sent, or the challenge it names, or else the address.
    /// The body value is only a bucket key: it never becomes an identity.
    /// </summary>
    internal static string PartitionKeyForAccount(HttpContext context, bool trustForwardedFor)
    {
        // The bucket is per account **and per endpoint**, so a registration never uses up the
        // sign-in budget, and a throttle on one route says nothing about the others.
        var endpoint = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;

        if (context.User.Identity?.IsAuthenticated == true)
        {
            var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                ?? context.User.FindFirst("sub")?.Value
                ?? context.User.FindFirst("user_id")?.Value;

            if (!string.IsNullOrWhiteSpace(userId))
            {
                return "user:" + endpoint + ":" + userId;
            }
        }

        if (context.Items[AuthPartitionMiddleware.AccountKeyItem] is string accountKey)
        {
            return "account:" + endpoint + ":" + accountKey;
        }

        return PartitionKeyForAddress(context, trustForwardedFor);
    }

    internal static string Hash(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32];
}
