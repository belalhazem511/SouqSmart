using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;

namespace SouqSmart.Tests;

/// <summary>
/// Integration tests for the two health endpoints.
/// The API boots with an intentionally unreachable DATABASE_URL so the test host
/// never needs a real Postgres instance. Liveness must return 200; readiness must
/// return 503 with the "not_ready" / "disconnected" envelope.
/// </summary>
public sealed class HealthEndpointsTests : IClassFixture<HealthEndpointsTests.Factory>
{
    private readonly HttpClient _client;

    public HealthEndpointsTests(Factory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Liveness_returns_200_ok()
    {
        var response = await _client.GetAsync("/api/v1/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        body.Should().ContainKey("status").WhoseValue.Should().Be("ok");
    }

    [Fact]
    public async Task Readiness_returns_503_when_database_unreachable()
    {
        var response = await _client.GetAsync("/api/v1/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        var body = await response.Content.ReadFromJsonAsync<ReadinessBody>();
        body.Should().NotBeNull();
        body!.Status.Should().Be("not_ready");
        body.Checks.Should().ContainKey("database").WhoseValue.Should().Be("disconnected");
    }

    [Fact]
    public async Task Liveness_content_type_is_json()
    {
        var response = await _client.GetAsync("/api/v1/health");

        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task Readiness_content_type_is_json()
    {
        var response = await _client.GetAsync("/api/v1/health/ready");

        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
    }

    private sealed record ReadinessBody(string Status, Dictionary<string, string> Checks);

    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Set the env var before the host reads configuration so
            // DatabaseConnection.Resolve() finds it during DI registration.
            Environment.SetEnvironmentVariable("DATABASE_URL",
                "postgresql://test:test@127.0.0.1:19999/test");

            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DATABASE_URL"] = "postgresql://test:test@127.0.0.1:19999/test",
                });
            });
        }
    }
}
