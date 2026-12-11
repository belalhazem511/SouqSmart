using System.Text.Json;

namespace SouqSmart.API.Security.RateLimiting;

/// <summary>
/// The limiter partitions before a handler runs, so it cannot read the body itself.
/// This middleware buffers a small JSON auth request once, remembers the `email` or
/// `challengeId` it carries, and rewinds the stream for the model binder.
/// </summary>
public sealed class AuthPartitionMiddleware(RequestDelegate next)
{
    public const string AccountKeyItem = "rate-limit:account-key";

    private const int MaxBufferedBytes = 8 * 1024;

    public async Task InvokeAsync(HttpContext context)
    {
        if (ShouldInspect(context))
        {
            var key = await ReadAccountKeyAsync(context);

            if (key is not null)
            {
                context.Items[AccountKeyItem] = key;
            }
        }

        await next(context);
    }

    private static bool ShouldInspect(HttpContext context) =>
        HttpMethods.IsPost(context.Request.Method)
        && context.Request.Path.StartsWithSegments("/api/v1/auth", StringComparison.OrdinalIgnoreCase)
        && context.Request.ContentType?.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) == true
        && context.Request.ContentLength is > 0 and <= MaxBufferedBytes;

    private static async Task<string?> ReadAccountKeyAsync(HttpContext context)
    {
        context.Request.EnableBuffering(MaxBufferedBytes);

        try
        {
            context.Request.Body.Position = 0;

            using var document = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
            var root = document.RootElement;

            if (TryString(root, "email") is { Length: > 0 } email)
            {
                return "email:" + email.Trim().ToLowerInvariant();
            }

            if (TryString(root, "challengeId") is { Length: > 0 } challenge)
            {
                return "challenge:" + challenge.ToLowerInvariant();
            }

            return null;
        }
        catch (JsonException)
        {
            // A malformed body is the validator's problem, not the limiter's.
            return null;
        }
        finally
        {
            context.Request.Body.Position = 0;
        }
    }

    private static string? TryString(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
