using Microsoft.Extensions.Configuration;
using Npgsql;

namespace SouqSmart.Infrastructure.Persistence;

/// <summary>
/// Resolves the database connection string from <c>DATABASE_URL</c> (runtime) and
/// <c>DIRECT_URL</c> (design-time / EF Core migrations).
/// </summary>
/// <remarks>
/// Accepted forms:
/// <list type="bullet">
/// <item>a <c>postgresql://</c> or <c>postgres://</c> URL; or</item>
/// <item>an Npgsql key/value connection string, which is returned unchanged.</item>
/// </list>
/// URL rules:
/// <list type="bullet">
/// <item>the last <c>@</c> delimits the credentials, so <c>@</c>, <c>:</c>, <c>/</c>, <c>#</c> and
/// <c>?</c> may appear literally in the password;</item>
/// <item>the query string starts at the last <c>?</c> only when the text after it contains <c>=</c>;
/// otherwise the <c>?</c> belongs to the database name;</item>
/// <item>percent escapes are decoded exactly once; a literal <c>%</c> that is not followed by two
/// hexadecimal digits is kept as is;</item>
/// <item>Supabase hosts (<c>*.supabase.com</c>, <c>*.supabase.co</c>) default to
/// <see cref="SslMode.Require"/> when no <c>sslmode</c> is given; an explicit value always wins;</item>
/// <item>the shared Supabase pooler requires a <c>&lt;role&gt;.&lt;project-ref&gt;</c> username;</item>
/// <item>unknown query parameters (for example <c>pgbouncer</c>) are ignored.</item>
/// </list>
/// Percent-encode reserved characters in passwords; literal support is best-effort.
/// Error messages never include the URL, the password or the generated connection string.
/// </remarks>
public static class DatabaseConnection
{
    public const string RuntimeVariable = "DATABASE_URL";
    public const string MigrationsVariable = "DIRECT_URL";
    public const string AllowRemoteMigrationsVariable = "SOUQ_ALLOW_REMOTE_MIGRATE";

    private const int DefaultConnectTimeoutSeconds = 5;

    /// <summary>
    /// Resolves the runtime connection string from <c>DATABASE_URL</c>.
    /// </summary>
    public static string Resolve(
        IConfiguration configuration,
        Func<string, string?>? environment = null)
    {
        var reader = environment ?? Environment.GetEnvironmentVariable;
        var value = Read(RuntimeVariable, configuration, reader);

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"{RuntimeVariable} is required. Set it to a PostgreSQL URL or an Npgsql key/value connection string.");
        }

        return Parse(value, RuntimeVariable).ConnectionString;
    }

    /// <summary>
    /// Resolves the design-time connection string used by <c>dotnet ef</c>.
    /// <c>DIRECT_URL</c> wins; otherwise <c>DATABASE_URL</c> is used, with a warning when it points at
    /// the transaction pooler, where migrations can fail.
    /// </summary>
    public static string ResolveForMigrations(
        IConfiguration configuration,
        Func<string, string?>? environment = null,
        Action<string>? onWarning = null)
    {
        var reader = environment ?? Environment.GetEnvironmentVariable;

        var direct = Read(MigrationsVariable, configuration, reader);
        if (!string.IsNullOrWhiteSpace(direct))
        {
            return GuardMigrations(reader, Parse(direct, MigrationsVariable).ConnectionString);
        }

        var runtime = Read(RuntimeVariable, configuration, reader);
        if (string.IsNullOrWhiteSpace(runtime))
        {
            throw new InvalidOperationException(
                $"{MigrationsVariable} or {RuntimeVariable} is required for EF Core migrations. " +
                $"Set {MigrationsVariable} to the Supabase session pooler (port 5432) or a direct connection.");
        }

        var parsed = Parse(runtime, RuntimeVariable);

        if (parsed.Port == TransactionPoolerPort || parsed.HasPgbouncer)
        {
            onWarning?.Invoke(
                $"{MigrationsVariable} is not set; using {RuntimeVariable} for migrations. " +
                "Migrations through the transaction pooler (port 6543) can fail because they rely on " +
                $"advisory locks and prepared statements. Set {MigrationsVariable} to the session pooler " +
                "(port 5432) or a direct connection.");
        }

        return GuardMigrations(reader, parsed.ConnectionString);
    }

    /// <summary>
    /// Converts a <c>postgresql://</c> URL to an Npgsql key/value connection string.
    /// Key/value strings are returned unchanged. Exposed for tests.
    /// </summary>
    public static string FromPostgresUrl(string value) => Parse(value, RuntimeVariable).ConnectionString;

    private const int TransactionPoolerPort = 6543;
    private const int DefaultPort = 5432;

    private static string? Read(string name, IConfiguration configuration, Func<string, string?> reader)
    {
        var fromConfiguration = configuration[name];
        return string.IsNullOrWhiteSpace(fromConfiguration) ? reader(name) : fromConfiguration;
    }

    /// <summary>
    /// Design-time guard: a migration may only touch 127.0.0.1, localhost or ::1. A deliberate
    /// remote apply needs <c>SOUQ_ALLOW_REMOTE_MIGRATE=yes</c> in that shell. The refusal message
    /// names only the flag and never a host, user or password.
    /// </summary>
    private static string GuardMigrations(Func<string, string?> reader, string connectionString)
    {
        if (IsLocalConnection(connectionString))
        {
            return connectionString;
        }

        var allow = reader(AllowRemoteMigrationsVariable)?.Trim();
        if (string.Equals(allow, "yes", StringComparison.OrdinalIgnoreCase))
        {
            return connectionString;
        }

        throw new InvalidOperationException(
            $"Remote database migrations are refused. Set {AllowRemoteMigrationsVariable}=yes in this " +
            "shell only for a deliberate remote apply.");
    }

    /// <summary>
    /// True only when every host in the connection string is exactly 127.0.0.1, localhost or ::1.
    /// A name that merely contains "localhost" elsewhere is not local. Shared by the migration
    /// guard and the first-Admin bootstrap tool.
    /// </summary>
    public static bool IsLocalConnection(string connectionString)
    {
        var host = new NpgsqlConnectionStringBuilder(connectionString).Host ?? string.Empty;
        var hosts = host.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return hosts.Length > 0 && hosts.All(IsLocalHost);
    }

    public static bool IsLocalHost(string host)
    {
        var value = host.Trim();
        if (value.StartsWith('[') && value.EndsWith(']'))
        {
            value = value[1..^1];
        }

        return value.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || value.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || value.Equals("::1", StringComparison.OrdinalIgnoreCase);
    }

    private static ParsedConnection Parse(string value, string variableName)
    {
        var trimmed = value.Trim();

        if (!TryStripScheme(trimmed, out var rest))
        {
            if (trimmed.Contains('='))
            {
                return new ParsedConnection(trimmed, DefaultPort, HasPgbouncer: false);
            }

            throw new InvalidOperationException(
                $"{variableName} must be a postgresql:// URL or an Npgsql key/value connection string.");
        }

        var at = rest.LastIndexOf('@');
        var userInfo = at >= 0 ? rest[..at] : string.Empty;
        var hostAndPath = at >= 0 ? rest[(at + 1)..] : rest;

        var slash = hostAndPath.IndexOf('/');
        var authority = slash >= 0 ? hostAndPath[..slash] : hostAndPath;
        var pathAndQuery = slash >= 0 ? hostAndPath[(slash + 1)..] : string.Empty;

        var (host, port) = SplitAuthority(authority, variableName);
        var (username, password) = SplitCredentials(userInfo);
        var (database, query) = SplitDatabaseAndQuery(pathAndQuery, variableName);

        var sslMode = default(SslMode?);
        var connectTimeout = default(int?);
        var hasPgbouncer = false;

        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = pair.IndexOf('=');
            var key = (equals >= 0 ? pair[..equals] : pair).Trim();
            var queryValue = equals >= 0 ? pair[(equals + 1)..] : string.Empty;

            switch (key.ToLowerInvariant())
            {
                case "sslmode":
                    sslMode = ParseSslMode(queryValue, variableName);
                    break;
                case "connect_timeout":
                    connectTimeout = ParseConnectTimeout(queryValue, variableName);
                    break;
                case "pgbouncer":
                    hasPgbouncer = true;
                    break;
                default:
                    break;
            }
        }

        if (IsSharedPoolerHost(host) && !username.Contains('.'))
        {
            throw new InvalidOperationException(
                $"{variableName}: the shared Supabase pooler requires a pooler username of the form " +
                "'<role>.<project-ref>' (for example 'postgres.abcdefghijklmnop').");
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Port = port,
            Database = database,
            Timeout = connectTimeout ?? DefaultConnectTimeoutSeconds,
        };

        if (username.Length > 0)
        {
            builder.Username = username;
        }

        if (password.Length > 0)
        {
            builder.Password = password;
        }

        if (sslMode is not null)
        {
            builder.SslMode = sslMode.Value;
        }
        else if (IsSupabaseHost(host))
        {
            builder.SslMode = SslMode.Require;
        }

        // Npgsql resets a reused pooled connection with DISCARD ALL. The shared Supabase
        // transaction pooler (port 6543, or a URL marked pgbouncer=true) does not run that reset
        // as a transaction: the first statement on a reused connection waits until it times out
        // (observed on the hosted test project: /health/ready answered 503 after ~30 s).
        // Npgsql's PgBouncer guidance is to disable the reset for transaction/statement pooling.
        // The API keeps no session state on a connection: no SET, no temporary tables, and its
        // advisory locks are transaction-scoped (pg_advisory_xact_lock).
        if (port == TransactionPoolerPort || hasPgbouncer)
        {
            builder.NoResetOnClose = true;
        }

        return new ParsedConnection(builder.ConnectionString, port, hasPgbouncer);
    }

    private static bool TryStripScheme(string value, out string rest)
    {
        foreach (var scheme in new[] { "postgresql://", "postgres://" })
        {
            if (value.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
            {
                rest = value[scheme.Length..];
                return true;
            }
        }

        rest = value;
        return false;
    }

    private static (string Host, int Port) SplitAuthority(string authority, string variableName)
    {
        if (authority.Length == 0)
        {
            throw new InvalidOperationException($"{variableName}: the URL is missing a host.");
        }

        string host;
        string portText;

        if (authority[0] == '[')
        {
            var closing = authority.IndexOf(']');
            if (closing < 0)
            {
                throw new InvalidOperationException($"{variableName}: the URL has an invalid IPv6 host.");
            }

            host = authority[1..closing];
            var afterHost = authority[(closing + 1)..];
            portText = afterHost.StartsWith(':') ? afterHost[1..] : string.Empty;
        }
        else
        {
            var colon = authority.LastIndexOf(':');
            host = colon >= 0 ? authority[..colon] : authority;
            portText = colon >= 0 ? authority[(colon + 1)..] : string.Empty;
        }

        if (host.Length == 0)
        {
            throw new InvalidOperationException($"{variableName}: the URL is missing a host.");
        }

        var port = DefaultPort;

        if (portText.Length > 0 && (!int.TryParse(portText, out port) || port is < 1 or > 65535))
        {
            throw new InvalidOperationException(
                $"{variableName}: the port must be a number between 1 and 65535.");
        }

        return (host, port);
    }

    private static (string Username, string Password) SplitCredentials(string userInfo)
    {
        if (userInfo.Length == 0)
        {
            return (string.Empty, string.Empty);
        }

        var colon = userInfo.IndexOf(':');
        var username = colon >= 0 ? userInfo[..colon] : userInfo;
        var password = colon >= 0 ? userInfo[(colon + 1)..] : string.Empty;

        return (Decode(username), Decode(password));
    }

    private static (string Database, string Query) SplitDatabaseAndQuery(
        string pathAndQuery,
        string variableName)
    {
        var fragment = pathAndQuery.IndexOf('#');
        if (fragment >= 0)
        {
            pathAndQuery = pathAndQuery[..fragment];
        }

        var question = pathAndQuery.LastIndexOf('?');
        if (question >= 0 && pathAndQuery[(question + 1)..].Contains('='))
        {
            var database = Decode(pathAndQuery[..question]);
            if (database.Length == 0)
            {
                throw new InvalidOperationException($"{variableName}: the URL is missing a database name.");
            }

            return (database, pathAndQuery[(question + 1)..]);
        }

        var name = Decode(pathAndQuery);
        if (name.Length == 0)
        {
            throw new InvalidOperationException($"{variableName}: the URL is missing a database name.");
        }

        return (name, string.Empty);
    }

    private static SslMode ParseSslMode(string value, string variableName)
    {
        var normalized = value.Trim().Replace("-", string.Empty).Replace("_", string.Empty);

        if (Enum.TryParse<SslMode>(normalized, ignoreCase: true, out var mode) && Enum.IsDefined(mode))
        {
            return mode;
        }

        throw new InvalidOperationException(
            $"{variableName}: unknown sslmode '{value}'. " +
            "Valid: disable, allow, prefer, require, verify-ca, verify-full.");
    }

    private static int ParseConnectTimeout(string value, string variableName)
    {
        if (int.TryParse(value, out var seconds) && seconds > 0)
        {
            return seconds;
        }

        throw new InvalidOperationException(
            $"{variableName}: connect_timeout must be a positive number of seconds.");
    }

    private static string Decode(string value) => Uri.UnescapeDataString(value);

    private static bool IsSupabaseHost(string host) =>
        host.EndsWith(".supabase.com", StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith(".supabase.co", StringComparison.OrdinalIgnoreCase);

    private static bool IsSharedPoolerHost(string host) =>
        host.Contains("pooler.supabase.com", StringComparison.OrdinalIgnoreCase);

    private readonly record struct ParsedConnection(
        string ConnectionString,
        int Port,
        bool HasPgbouncer);
}
