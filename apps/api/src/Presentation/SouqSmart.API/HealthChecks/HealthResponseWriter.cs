using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SouqSmart.API.HealthChecks;

/// <summary>
/// Writes the consumer-facing health payloads. The shapes are part of the API
/// contract and must stay byte-identical to the NestJS responses.
/// </summary>
public static class HealthResponseWriter
{
    public static Task WriteLivenessAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";

        return context.Response.WriteAsJsonAsync(new { status = "ok" });
    }

    public static Task WriteReadinessAsync(HttpContext context, HealthReport report)
    {
        var healthy = report.Status == HealthStatus.Healthy;

        context.Response.StatusCode = healthy ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable;
        context.Response.ContentType = "application/json; charset=utf-8";

        return healthy
            ? context.Response.WriteAsJsonAsync(new
            {
                status = "ready",
                checks = new { database = "connected" },
            })
            : context.Response.WriteAsJsonAsync(new
            {
                status = "not_ready",
                checks = new { database = "disconnected" },
            });
    }
}
