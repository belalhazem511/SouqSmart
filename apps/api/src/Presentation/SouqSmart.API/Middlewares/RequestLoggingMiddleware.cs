using System.Diagnostics;

namespace SouqSmart.API.Middlewares;

public class RequestLoggingMiddleware(RequestDelegate next)
{
    private const string CorrelationHeader = "x-correlation-id";

    public async Task InvokeAsync(HttpContext context, ILogger<RequestLoggingMiddleware> logger)
    {
        var correlationId = context.Request.Headers[CorrelationHeader].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(correlationId))
        {
            correlationId = Guid.NewGuid().ToString();
        }

        context.Response.Headers[CorrelationHeader] = correlationId;

        var stopwatch = Stopwatch.StartNew();

        await next(context);

        logger.LogInformation(
            "{Method} {Path} responded {StatusCode} in {ElapsedMilliseconds}ms [{CorrelationId}]",
            context.Request.Method,
            context.Request.Path,
            context.Response.StatusCode,
            stopwatch.ElapsedMilliseconds,
            correlationId);
    }
}
