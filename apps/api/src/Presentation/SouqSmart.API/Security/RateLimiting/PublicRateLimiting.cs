using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace SouqSmart.API.Security.RateLimiting;

/// <summary>
/// The policies beyond the credential routes: catalog reads, the two expensive catalog routes,
/// authenticated writes and a global fallback. Every limit comes from `RateLimits:<group>` in
/// configuration, and a rejection uses the same envelope and `Retry-After` as the auth limiter.
/// </summary>
public static partial class RateLimitPolicies
{
    public const string CatalogRead = "catalog-read";

    public const string CatalogSearch = "catalog-search";

    public const string AuthenticatedWrite = "authenticated-write";

    public const string CartWrite = "cart-write";

    public const string CouponApply = "coupon-apply";

    public const string Checkout = "checkout";

    public const string OrderWrite = "order-write";

    public const string PaymentWrite = "payment-write";

    public const string Webhook = "webhook";

    public const string QuotationCreate = "quotation-create";

    public const string QuotationOfferWrite = "quotation-offer-write";

    public const string QuotationAccept = "quotation-accept";

    public const string QuotationPdf = "quotation-pdf";

    public const string InstallationCreate = "installation-create";

    public const string InstallationWrite = "installation-write";

    public const string ConsultationCreate = "consultation-create";

    public const string ConsultationWrite = "consultation-write";
    public const string SupportTicketCreate = "support-ticket-create";
    public const string MessageWrite = "message-write";
}

public static class PublicRateLimiting
{
    /// <summary>Health checks must answer even when a client is throttled.</summary>
    private static readonly PathString HealthPrefix = new("/api/v1/health");

    public static IServiceCollection AddPublicRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy<string>(RateLimitPolicies.CatalogRead, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    AuthRateLimiting.PartitionKeyForAddress(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.CatalogRead));
            });

            options.AddPolicy<string>(RateLimitPolicies.CatalogSearch, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "search:" + AuthRateLimiting.PartitionKeyForAddress(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.CatalogSearch));
            });

            options.AddPolicy<string>(RateLimitPolicies.AuthenticatedWrite, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.Writes));
            });

            options.AddPolicy<string>(RateLimitPolicies.CartWrite, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "cart:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.CartWrite));
            });

            options.AddPolicy<string>(RateLimitPolicies.CouponApply, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "coupon:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.CouponApply));
            });

            options.AddPolicy<string>(RateLimitPolicies.Checkout, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "checkout:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.Checkout));
            });

            options.AddPolicy<string>(RateLimitPolicies.OrderWrite, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "order-write:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.OrderWrite));
            });

            options.AddPolicy<string>(RateLimitPolicies.PaymentWrite, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "payment:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.PaymentWrite));
            });

            options.AddPolicy<string>(RateLimitPolicies.Webhook, context =>
            {
                var limits = Limits(context);

                // The provider segment is matched by the handler against configuration; here it only
                // partitions the bucket, so a flood from one provider leaves the others untouched.
                var provider = context.Request.RouteValues["provider"]?.ToString() ?? "unknown";

                return RateLimitPartition.GetTokenBucketLimiter(
                    "webhook:" + provider + ":" + AuthRateLimiting.PartitionKeyForAddress(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.Webhook));
            });

            options.AddPolicy<string>(RateLimitPolicies.QuotationCreate, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "quotation-create:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.QuotationCreate));
            });

            options.AddPolicy<string>(RateLimitPolicies.QuotationOfferWrite, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "quotation-offer:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.QuotationOfferWrite));
            });

            options.AddPolicy<string>(RateLimitPolicies.QuotationAccept, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "quotation-accept:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.QuotationAccept));
            });

            options.AddPolicy<string>(RateLimitPolicies.QuotationPdf, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "quotation-pdf:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.QuotationPdf));
            });

            options.AddPolicy<string>(RateLimitPolicies.InstallationCreate, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "installation-create:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.InstallationCreate));
            });

            options.AddPolicy<string>(RateLimitPolicies.InstallationWrite, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "installation-write:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.InstallationWrite));
            });

            options.AddPolicy<string>(RateLimitPolicies.ConsultationCreate, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "consultation-create:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.ConsultationCreate));
            });

            options.AddPolicy<string>(RateLimitPolicies.ConsultationWrite, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "consultation-write:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.ConsultationWrite));
            });

            options.AddPolicy<string>(RateLimitPolicies.SupportTicketCreate, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "support-ticket-create:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.SupportTicketCreate));
            });

            options.AddPolicy<string>(RateLimitPolicies.MessageWrite, context =>
            {
                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "message-write:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.MessageWrite));
            });

            // The fallback is per caller, not global, so one busy client cannot throttle everyone.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                if (context.Request.Path.StartsWithSegments(HealthPrefix))
                {
                    return RateLimitPartition.GetNoLimiter("health");
                }

                var limits = Limits(context);

                return RateLimitPartition.GetTokenBucketLimiter(
                    "global:" + PartitionKeyForCaller(context, limits.TrustForwardedFor),
                    _ => AuthRateLimiting.Bucket(limits.Enabled, limits.Fallback));
            });

            options.OnRejected = async (context, cancellationToken) =>
            {
                var retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
                    : 60;

                await AuthRateLimiting.WriteRejectionAsync(context.HttpContext, retryAfterSeconds, cancellationToken);
            };
        });

        return services;
    }

    private static RateLimitOptions Limits(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;

    /// <summary>A signed-in caller is bucketed by user id; an anonymous one by address.</summary>
    private static string PartitionKeyForCaller(HttpContext context, bool trustForwardedFor)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                ?? context.User.FindFirst("sub")?.Value
                ?? context.User.FindFirst("user_id")?.Value;

            if (!string.IsNullOrWhiteSpace(userId))
            {
                return "user:" + userId;
            }
        }

        return AuthRateLimiting.PartitionKeyForAddress(context, trustForwardedFor);
    }
}
