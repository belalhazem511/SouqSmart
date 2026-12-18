using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Scalar.AspNetCore;
using SouqSmart.API.HealthChecks;
using SouqSmart.API.Middlewares;
using SouqSmart.API.Routing;
using SouqSmart.API.Security;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Infrastructure;

namespace SouqSmart.API.Extensions;

public static class Extensions
{
    public static IServiceCollection RegisterAllServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddControllers(options => options.Conventions.Add(new LowercaseRouteConvention()))
            .AddJsonOptions(options =>
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddOpenApi();
        services.AddApplicationServices();

        // A verification code written to a log is a usable credential. Development may opt in;
        // production must not start with the flag on, so a copied development configuration fails
        // at startup instead of leaking every sign-in code.
        if (environment.IsProduction()
            && configuration.GetValue<bool>("Auth:LogVerificationCodes"))
        {
            throw new InvalidOperationException(
                "Auth:LogVerificationCodes must not be enabled in Production.");
        }

        services.AddInfrastructureServices(configuration);

        services.AddHttpContextAccessor();
        services.AddScoped<HttpCallerContextAccessor>();
        services.AddScoped<ICallerContextAccessor>(provider => provider.GetRequiredService<HttpCallerContextAccessor>());

        services.AddAuthentication(SessionAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(
                SessionAuthenticationHandler.SchemeName, _ => { });

        services.AddAuthorization();

        services.AddAuthRateLimiting(configuration);
        services.AddPublicRateLimiting();

        services.AddCors(options => options.AddPolicy("web", policy =>
        {
            var origins = configuration.GetSection("Web:AllowedOrigins").Get<string[]>() ?? [];

            if (origins.Length == 0)
            {
                return;
            }

            policy.WithOrigins(origins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }));

        services.Configure<HostedServices.ReservationExpiryOptions>(
            configuration.GetSection(HostedServices.ReservationExpiryOptions.SectionName));
        services.AddHostedService<HostedServices.ReservationExpiryService>();
        services.AddHostedService<HostedServices.PaymentWindowExpiryService>();

        services.Configure<HostedServices.IdempotencyCleanupOptions>(
            configuration.GetSection(HostedServices.IdempotencyCleanupOptions.SectionName));
        services.AddHostedService<HostedServices.IdempotencyCleanupService>();
        services.Configure<HostedServices.QuotationExpiryOptions>(
            configuration.GetSection(HostedServices.QuotationExpiryOptions.SectionName));
        services.AddHostedService<HostedServices.QuotationExpiryService>();
        services.Configure<HostedServices.ConsultationExpiryOptions>(
            configuration.GetSection(HostedServices.ConsultationExpiryOptions.SectionName));
        services.AddHostedService<HostedServices.ConsultationExpiryService>();

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

        return services;
    }

    public static Task<WebApplication> ConfigureWebApplicationMiddlewaresAsync(this WebApplication app)
    {
        app.UseMiddleware<RequestLoggingMiddleware>();
        app.UseMiddleware<GlobalExceptionHandlingMiddleware>();

        // No server header, and a strict baseline for every response.
        app.Use(async (context, next) =>
        {
            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers.XFrameOptions = "DENY";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            await next();
        });

        app.UseCors("web");
        app.UseAuthentication();
        app.UseMiddleware<AuthPartitionMiddleware>();
        app.UseMiddleware<AuthIpRateLimitMiddleware>();
        app.UseRateLimiter();
        app.UseMiddleware<CsrfMiddleware>();
        app.UseAuthorization();

        app.MapOpenApi("/openapi/{documentName}.json");
        app.MapScalarApiReference("/api/docs", options =>
            options.AddDocument("v1", "Souq Smart API", "/openapi/v1.json"));

        app.MapHealthChecks("/api/v1/health", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = HealthResponseWriter.WriteLivenessAsync,
        });

        app.MapHealthChecks("/api/v1/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
            ResponseWriter = HealthResponseWriter.WriteReadinessAsync,
        });

        app.MapControllers();
        app.MapFallback(RouteNotFoundHandler.HandleAsync);

        return Task.FromResult(app);
    }
}
