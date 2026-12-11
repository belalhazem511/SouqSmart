using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Tests;

/// <summary>
/// Integration tests for <see cref="SouqSmart.API.Middlewares.GlobalExceptionHandlingMiddleware"/>.
///
/// Each test boots the full SouqSmart host. We inject a minimal API route /throw
/// (via a custom IStartupFilter that appends it to the endpoint data source) so
/// the exception travels through the full middleware chain and is caught by the
/// real GlobalExceptionHandlingMiddleware.
/// </summary>
public sealed class GlobalExceptionHandlingMiddlewareTests
{
    // ------------------------------------------------------------------ helpers

    private static HttpClient BuildClient(Exception exception, string? acceptLanguage = null)
    {
        var factory = new ThrowingFactory(exception);
        var client = factory.CreateClient();

        if (acceptLanguage is not null)
        {
            client.DefaultRequestHeaders.Add("Accept-Language", acceptLanguage);
        }

        return client;
    }

    private static async Task<ErrorResponse?> ReadErrorAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<ErrorResponse>(
            json,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    // ------------------------------------------------------------------ NotFoundException

    [Fact]
    public async Task NotFoundException_returns_404_with_NOT_FOUND_code()
    {
        var client = BuildClient(new NotFoundException());
        var response = await client.GetAsync("/throw");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var body = await ReadErrorAsync(response);
        body!.Code.Should().Be(ErrorCodes.NotFound);
        body.StatusCode.Should().Be(404);
    }

    // ------------------------------------------------------------------ BadRequestException

    [Fact]
    public async Task BadRequestException_returns_400_with_BAD_REQUEST_code()
    {
        var client = BuildClient(new BadRequestException());
        var response = await client.GetAsync("/throw");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await ReadErrorAsync(response);
        body!.Code.Should().Be(ErrorCodes.BadRequest);
        body.StatusCode.Should().Be(400);
    }

    // ------------------------------------------------------------------ ConflictException

    [Fact]
    public async Task ConflictException_returns_409_with_CONFLICT_code()
    {
        var client = BuildClient(new ConflictException());
        var response = await client.GetAsync("/throw");

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var body = await ReadErrorAsync(response);
        body!.Code.Should().Be(ErrorCodes.Conflict);
        body.StatusCode.Should().Be(409);
    }

    // ------------------------------------------------------------------ UnAuthorizedException

    [Fact]
    public async Task UnAuthorizedException_returns_401()
    {
        var client = BuildClient(new UnAuthorizedException());
        var response = await client.GetAsync("/throw");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var body = await ReadErrorAsync(response);
        body!.Code.Should().Be(ErrorCodes.Unauthorized);
        body.StatusCode.Should().Be(401);
    }

    // ------------------------------------------------------------------ ForbiddenException

    [Fact]
    public async Task ForbiddenException_returns_403()
    {
        var client = BuildClient(new ForbiddenException());
        var response = await client.GetAsync("/throw");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var body = await ReadErrorAsync(response);
        body!.Code.Should().Be(ErrorCodes.Forbidden);
        body.StatusCode.Should().Be(403);
    }

    // ------------------------------------------------------------------ Unhandled exception

    [Fact]
    public async Task UnhandledException_returns_500_with_SERVER_ERROR_code()
    {
        var client = BuildClient(new InvalidOperationException("boom"));
        var response = await client.GetAsync("/throw");

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        var body = await ReadErrorAsync(response);
        body!.Code.Should().Be(ErrorCodes.ServerError);
        body.StatusCode.Should().Be(500);
    }

    // ------------------------------------------------------------------ Content-Type

    [Fact]
    public async Task Response_content_type_is_json()
    {
        var client = BuildClient(new NotFoundException());
        var response = await client.GetAsync("/throw");

        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
    }

    // ------------------------------------------------------------------ Localisation

    [Fact]
    public async Task NotFoundException_returns_Arabic_message_when_ar_locale()
    {
        var client = BuildClient(new NotFoundException(), acceptLanguage: "ar");
        var response = await client.GetAsync("/throw");

        var body = await ReadErrorAsync(response);
        body!.ErrorMessage.Should().Be(ErrorMessages.Get(ErrorCodes.NotFound, "ar"));
    }

    [Fact]
    public async Task NotFoundException_returns_English_message_by_default()
    {
        var client = BuildClient(new NotFoundException());
        var response = await client.GetAsync("/throw");

        var body = await ReadErrorAsync(response);
        body!.ErrorMessage.Should().Be(ErrorMessages.Get(ErrorCodes.NotFound, "en"));
    }

    // ------------------------------------------------------------------ Route-not-found fallback

    [Fact]
    public async Task Unknown_route_returns_404_with_the_shared_envelope()
    {
        // G-01: the fallback now uses ErrorResponse with ROUTE_NOT_FOUND, not the
        // earlier Express-style {message,error,statusCode} body.
        var factory = new ThrowingFactory(null);
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/nope");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");

        var body = await ReadErrorAsync(response);
        body!.Code.Should().Be(ErrorCodes.RouteNotFound);
        body.StatusCode.Should().Be(404);
    }

    // ------------------------------------------------------------------ factory

    private sealed class ThrowingFactory : WebApplicationFactory<Program>
    {
        private readonly Exception? _exception;

        public ThrowingFactory(Exception? exception) => _exception = exception;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Ensure DATABASE_URL is available before DI registration.
            Environment.SetEnvironmentVariable("DATABASE_URL",
                "postgresql://test:test@127.0.0.1:19999/test");

            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DATABASE_URL"] = "postgresql://test:test@127.0.0.1:19999/test",
                });
            });

            if (_exception is not null)
            {
                var captured = _exception;
                builder.ConfigureTestServices(services =>
                {
                    // Store the exception in DI so the endpoint delegate can retrieve it.
                    services.AddSingleton(new ThrowPayload(captured));
                });

                builder.ConfigureTestServices(services =>
                {
                    // Register a startup filter that appends a /throw endpoint using
                    // the routing infrastructure already in the pipeline. The route
                    // runs inside GlobalExceptionHandlingMiddleware's try/catch because
                    // it is dispatched through MapControllers/routing.
                    services.AddSingleton<IStartupFilter, ThrowEndpointFilter>();
                });
            }
        }
    }

    // ------------------------------------------------------------------ helpers

    private sealed record ThrowPayload(Exception Exception);

    private sealed class ThrowEndpointFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                next(app);

                // Append a minimal-API route after the existing pipeline so it is
                // reached by the routing middleware already registered by Program.cs.
                // GlobalExceptionHandlingMiddleware sits before routing and catches
                // exceptions thrown from endpoint delegates.
                app.UseEndpoints(endpoints =>
                {
                    endpoints.MapGet("/throw", context =>
                    {
                        var payload = context.RequestServices.GetRequiredService<ThrowPayload>();
                        throw payload.Exception;
                    });
                });
            };
        }
    }
}
