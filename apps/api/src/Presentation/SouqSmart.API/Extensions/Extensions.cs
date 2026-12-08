using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Scalar.AspNetCore;
using SouqSmart.API.HealthChecks;
using SouqSmart.API.Middlewares;
using SouqSmart.API.Routing;
using SouqSmart.Application;
using SouqSmart.Infrastructure;

namespace SouqSmart.API.Extensions;

public static class Extensions
{
    public static IServiceCollection RegisterAllServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddControllers(options => options.Conventions.Add(new LowercaseRouteConvention()))
            .AddJsonOptions(options =>
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddOpenApi();
        services.AddApplicationServices();
        services.AddInfrastructureServices(configuration);

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

        return services;
    }

    public static Task<WebApplication> ConfigureWebApplicationMiddlewaresAsync(this WebApplication app)
    {
        app.UseMiddleware<RequestLoggingMiddleware>();
        app.UseMiddleware<GlobalExceptionHandlingMiddleware>();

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
