using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SouqSmart.Application.Features.Authentication;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.AdminBootstrap;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.AdminBootstrap;

/// <summary>
/// One migrated template database per test class, created from SOUQSMART_TEST_DATABASE and
/// dropped when the class finishes. Each test clones it in milliseconds instead of migrating
/// 15 migrations again and again; every clone still starts with zero accounts.
/// </summary>
public sealed class AdminBootstrapTemplate : IAsyncLifetime
{
    private string _maintenanceConnectionString = null!;

    private string _templateName = null!;

    public string MaintenanceConnectionString => _maintenanceConnectionString;

    public string TemplateName => _templateName;

    public async Task InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable(PostgresFixture.Variable);
        if (string.IsNullOrWhiteSpace(configured))
        {
            throw new InvalidOperationException(
                $"{PostgresFixture.Variable} is not set. The bootstrap tests need a disposable local PostgreSQL server.");
        }

        var builder = new NpgsqlConnectionStringBuilder(configured) { SslMode = SslMode.Disable };
        if (!IsLocalHost(builder.Host))
        {
            throw new InvalidOperationException(
                "REMOTE database refused: the bootstrap tests use only a disposable local PostgreSQL.");
        }

        Console.WriteLine("LOCAL");

        _maintenanceConnectionString = builder.ConnectionString;
        _templateName = $"souqsmart_bootstrap_tpl_{Guid.NewGuid():N}"[..31];

        await using (var connection = new NpgsqlConnection(_maintenanceConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE \"{_templateName}\"";
            await command.ExecuteNonQueryAsync();
        }

        // Pooling is off for the migration connection, so no pooled connection holds the
        // template open when a test clones it with CREATE DATABASE ... TEMPLATE.
        var templateConnectionString = new NpgsqlConnectionStringBuilder(_maintenanceConnectionString)
        {
            Database = _templateName,
            SslMode = SslMode.Disable,
            Pooling = false,
        }.ConnectionString;

        var options = new DbContextOptionsBuilder<SouqSmartDbContext>()
            .UseNpgsql(templateConnectionString)
            .Options;

        await using var context = new SouqSmartDbContext(options);
        await context.Database.MigrateAsync();
        NpgsqlConnection.ClearAllPools();
    }

    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();

        await using var connection = new NpgsqlConnection(_maintenanceConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"DROP DATABASE IF EXISTS \"{_templateName}\" WITH (FORCE)";
        await command.ExecuteNonQueryAsync();
    }

    internal static bool IsLocalHost(string? host) =>
        string.Equals(host, "127.0.0.1", StringComparison.Ordinal)
        || string.Equals(host, "localhost", StringComparison.Ordinal)
        || string.Equals(host, "::1", StringComparison.Ordinal);
}

/// <summary>
/// A fresh disposable local PostgreSQL database for one bootstrap test: cloned from the migrated
/// template (same schema, zero accounts) and dropped afterwards.
/// </summary>
public sealed class AdminBootstrapTestDatabase : IAsyncDisposable
{
    private string _maintenanceConnectionString = null!;

    private string _databaseName = null!;

    public string ConnectionString { get; private set; } = null!;

    public DbContextOptions<SouqSmartDbContext> Options { get; private set; } = null!;

    public static async Task<AdminBootstrapTestDatabase> CreateAsync(AdminBootstrapTemplate template)
    {
        var database = new AdminBootstrapTestDatabase
        {
            _maintenanceConnectionString = template.MaintenanceConnectionString,
            _databaseName = $"souqsmart_bootstrap_{Guid.NewGuid():N}"[..31],
        };

        await using (var connection = new NpgsqlConnection(database._maintenanceConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE \"{database._databaseName}\" TEMPLATE \"{template.TemplateName}\"";
            await command.ExecuteNonQueryAsync();
        }

        database.ConnectionString = new NpgsqlConnectionStringBuilder(database._maintenanceConnectionString)
        {
            Database = database._databaseName,
            SslMode = SslMode.Disable,
        }.ConnectionString;

        database.Options = new DbContextOptionsBuilder<SouqSmartDbContext>()
            .UseNpgsql(database.ConnectionString)
            .Options;

        return database;
    }

    public SouqSmartDbContext CreateContext() => new(Options);

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();

        await using var connection = new NpgsqlConnection(_maintenanceConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)";
        await command.ExecuteNonQueryAsync();
    }
}

/// <summary>Runs the built console tool as a real separate process and captures its output.</summary>
public static class AdminBootstrapToolProcess
{
    public sealed record Result(int ExitCode, string StandardOutput, string StandardError);

    public static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "apps", "api", "SouqSmart.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("repository root was not found above the test output");
    }

    public static string ToolAssemblyPath()
    {
        var root = RepositoryRoot();
        var configuration = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            .Parent?.Name ?? "Release";

        var candidates = new[]
        {
            Path.Combine(root, "tools", "Souq.AdminBootstrap", "bin", configuration, "net10.0", "Souq.AdminBootstrap.dll"),
            Path.Combine(root, "tools", "Souq.AdminBootstrap", "bin", "Release", "net10.0", "Souq.AdminBootstrap.dll"),
        };

        return candidates.FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException(
                "The bootstrap tool assembly is missing. Build the solution first: dotnet build SouqSmart.slnx -c Release.");
    }

    public static ProcessStartInfo StartInfo(
        string connectionString,
        string email,
        string password,
        IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var info = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = RepositoryRoot(),
        };

        info.ArgumentList.Add(ToolAssemblyPath());
        info.Environment[DatabaseConnection.MigrationsVariable] = connectionString;
        info.Environment.Remove(DatabaseConnection.RuntimeVariable);
        info.Environment[AdminBootstrapCli.EmailVariable] = email;
        info.Environment[AdminBootstrapCli.PasswordVariable] = password;
        info.Environment.Remove(DatabaseConnection.AllowRemoteMigrationsVariable);

        if (overrides is not null)
        {
            foreach (var pair in overrides)
            {
                if (pair.Value is null)
                {
                    info.Environment.Remove(pair.Key);
                }
                else
                {
                    info.Environment[pair.Key] = pair.Value;
                }
            }
        }

        return info;
    }

    public static async Task<Result> RunAsync(
        string connectionString,
        string email,
        string password,
        IReadOnlyDictionary<string, string?>? overrides = null)
    {
        using var process = new Process { StartInfo = StartInfo(connectionString, email, password, overrides) };
        process.Start();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(90));
        return new Result(process.ExitCode, await stdout, await stderr);
    }
}

/// <summary>Real API host on the same disposable database. No store is replaced.</summary>
public sealed class AdminBootstrapApiHost : WebApplicationFactory<Program>
{
    public const string SpaOrigin = "http://localhost:5173";

    private readonly string _connectionString;

    public AdminBootstrapApiHost(string connectionString)
    {
        _connectionString = connectionString;

        // Program reads DATABASE_URL while registering services, before WebApplicationFactory's
        // ConfigureWebHost callbacks run. Set it in the process environment first, like
        // S11RealPostgresHost; ConfigureTestServices below pins this host to the same database.
        Environment.SetEnvironmentVariable("DATABASE_URL", connectionString);
        Environment.SetEnvironmentVariable("DIRECT_URL", connectionString);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DATABASE_URL"] = _connectionString,
            ["DIRECT_URL"] = _connectionString,
            ["Auth:CookieSecure"] = "false",
            ["Web:AllowedOrigins:0"] = SpaOrigin,
            ["Auth:SecretEncryptionKey"] = Convert.ToBase64String(new byte[32]),
            ["RateLimits:Ip:Burst"] = "100000",
            ["RateLimits:Account:Burst"] = "100000",
            ["RateLimits:CatalogRead:Burst"] = "100000",
            ["RateLimits:CatalogSearch:Burst"] = "100000",
            ["RateLimits:Writes:Burst"] = "100000",
            ["RateLimits:Fallback:Burst"] = "100000",
            ["RateLimits:InstallationCreate:Burst"] = "100000",
            ["RateLimits:InstallationWrite:Burst"] = "100000",
            ["RateLimits:SupportTicketCreate:Burst"] = "100000",
            ["RateLimits:MessageWrite:Burst"] = "100000",
            ["RateLimits:CartWrite:Burst"] = "100000",
            ["RateLimits:CouponApply:Burst"] = "100000",
            ["RateLimits:Checkout:Burst"] = "100000",
            ["RateLimits:PaymentWrite:Burst"] = "100000",
            ["RateLimits:Webhook:Burst"] = "100000",
        }));

        builder.ConfigureTestServices(services =>
        {
            Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions
                .RemoveAll<DbContextOptions<SouqSmartDbContext>>(services);
            services.AddDbContext<SouqSmartDbContext>(options => options.UseNpgsql(_connectionString));
        });
    }
}

/// <summary>Minimal browser cookie jar: parses Set-Cookie, removes cleared cookies, adds CSRF.</summary>
public sealed class AdminBootstrapBrowser
{
    private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);

    private readonly HttpClient _client;

    public AdminBootstrapBrowser(AdminBootstrapApiHost host)
    {
        _client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        _client.DefaultRequestHeaders.Add("Origin", AdminBootstrapApiHost.SpaOrigin);
    }

    public string? SessionCookie => _cookies.TryGetValue("ss_session", out var value) ? value : null;

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);

        if (body is not null)
        {
            request.Content = System.Net.Http.Json.JsonContent.Create(body);
        }

        if (_cookies.Count > 0)
        {
            request.Headers.Add("Cookie", string.Join("; ", _cookies.Select(pair => $"{pair.Key}={pair.Value}")));
        }

        if (_cookies.TryGetValue("ss_csrf", out var csrf) && method != HttpMethod.Get)
        {
            request.Headers.Add("X-CSRF-TOKEN", csrf);
        }

        var response = await _client.SendAsync(request);
        Update(response);
        return response;
    }

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private void Update(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return;
        }

        foreach (var value in values)
        {
            var part = value.Split(';')[0];
            var index = part.IndexOf('=');
            if (index <= 0)
            {
                continue;
            }

            var name = part[..index];
            var cookieValue = part[(index + 1)..];

            if (cookieValue.Length == 0
                || value.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase))
            {
                _cookies.Remove(name);
            }
            else
            {
                _cookies[name] = cookieValue;
            }
        }
    }
}
