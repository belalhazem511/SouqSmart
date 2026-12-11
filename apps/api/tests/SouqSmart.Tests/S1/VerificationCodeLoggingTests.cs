using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using SouqSmart.API.Extensions;
using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Tests.S1;

/// <summary>
/// A verification code written to a log is a working credential. Development may turn the adapter
/// on to test the flow; production may not start with it on, and no committed settings file may
/// enable it.
/// </summary>
public sealed class VerificationCodeLoggingTests
{
    private const string LocalConnection =
        "Host=127.0.0.1;Port=55432;Database=souqsmart;Username=postgres";

    [Fact]
    public void A_production_host_refuses_to_start_with_code_logging()
    {
        var configuration = Configuration("Production", enabled: true);
        var environment = Environment("Production");

        var start = () => new ServiceCollection()
            .AddLogging()
            .RegisterAllServices(configuration, environment);

        start.Should().Throw<InvalidOperationException>()
            .WithMessage("*LogVerificationCodes*");
    }

    [Fact]
    public void A_development_host_may_opt_in()
    {
        var services = new ServiceCollection()
            .AddLogging()
            .RegisterAllServices(Configuration("Development", enabled: true), Environment("Development"));

        var sender = services.BuildServiceProvider().GetRequiredService<IVerificationCodeSender>();
        var sent = sender.SendAsync(
            "developer@example.test", "123456", SouqSmart.Domain.Enums.VerificationPurpose.EmailVerification,
            default);

        sent.IsCompletedSuccessfully.Should().BeTrue();
    }

    [Fact]
    public void No_committed_appsettings_enables_code_logging()
    {
        // The test reads the copies the build places next to the assembly, so a committed file that
        // turns the flag on fails here.
        foreach (var file in new[] { "appsettings.json", "appsettings.Development.json" })
        {
            var path = Path.Combine(AppContext.BaseDirectory, file);
            File.Exists(path).Should().BeTrue($"{file} must be present in the build output");

            new ConfigurationBuilder()
                .AddJsonFile(path)
                .Build()
                .GetSection("Auth")
                .GetValue<bool>("LogVerificationCodes")
                .Should().BeFalse($"{file} must not log verification codes");
        }
    }

    private static IConfiguration Configuration(string environmentName, bool enabled) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ASPNETCORE_ENVIRONMENT"] = environmentName,
                ["Auth:LogVerificationCodes"] = enabled ? "true" : "false",
                ["DATABASE_URL"] = LocalConnection,
                ["DIRECT_URL"] = LocalConnection,
            })
            .Build();

    private static IHostEnvironment Environment(string name)
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(name);

        return environment;
    }
}
