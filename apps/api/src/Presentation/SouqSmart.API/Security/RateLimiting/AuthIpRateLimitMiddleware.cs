using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace SouqSmart.API.Security.RateLimiting;

/// <summary>
/// Per-address bucket for the routes that can be guessed at. A single endpoint may carry only
/// one rate-limit attribute, so the address bucket runs here and the account bucket is metadata.
/// </summary>
public sealed class AuthIpRateLimitMiddleware(
    RequestDelegate next,
    PartitionedRateLimiter<string> limiter,
    IOptions<RateLimitOptions> options)
{
    private static readonly HashSet<string> LimitedPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/v1/auth/register",
        "/api/v1/auth/login",
        "/api/v1/auth/google",
        "/api/v1/auth/verify-email",
        "/api/v1/auth/resend-code",
        "/api/v1/auth/forgot-password",
        "/api/v1/auth/reset-password",
        "/api/v1/auth/verify-2fa",
        "/api/v1/auth/recover-2fa",
        "/api/v1/auth/2fa/setup",
        "/api/v1/auth/2fa/enable",
        "/api/v1/files/uploads",
    };

    public async Task InvokeAsync(HttpContext context, ILogger<AuthIpRateLimitMiddleware> logger)
    {
        if (!HttpMethods.IsPost(context.Request.Method) || !LimitedPaths.Contains(context.Request.Path.Value ?? string.Empty))
        {
            await next(context);
            return;
        }

        var settings = options.Value;

        if (!settings.Enabled)
        {
            await next(context);
            return;
        }

        var key = AuthRateLimiting.PartitionKeyForAddress(context, settings.TrustForwardedFor);

        using var lease = await limiter.AcquireAsync(key, 1, context.RequestAborted);

        if (!lease.IsAcquired)
        {
            var retryAfter = lease.TryGetMetadata(MetadataName.RetryAfter, out var metadata)
                ? Math.Max(1, (int)Math.Ceiling(metadata.TotalSeconds))
                : 60;

            logger.LogWarning("Rate limit hit on {Method} {Path}", context.Request.Method, context.Request.Path);

            await AuthRateLimiting.WriteRejectionAsync(context, retryAfter, context.RequestAborted);
            return;
        }

        await next(context);
    }
}
