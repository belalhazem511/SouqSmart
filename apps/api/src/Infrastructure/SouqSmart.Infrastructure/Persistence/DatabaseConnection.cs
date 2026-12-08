using Microsoft.Extensions.Configuration;
using Npgsql;

namespace SouqSmart.Infrastructure.Persistence;

/// <summary>
/// Resolves the database connection string from <c>DATABASE_URL</c>.
/// Accepts both the repository's <c>postgresql://</c> URI form (kept compatible with
/// docker-compose and <c>.env.example</c>) and a plain Npgsql key/value string.
/// </summary>
public static class DatabaseConnection
{
    public static string Resolve(IConfiguration configuration)
    {
        var value = configuration["DATABASE_URL"] ?? Environment.GetEnvironmentVariable("DATABASE_URL");

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                "DATABASE_URL is required. Set it to a PostgreSQL connection string.");
        }

        return IsPostgresUri(value) ? FromUri(value) : value;
    }

    private static bool IsPostgresUri(string value) =>
        value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase);

    private static string FromUri(string value)
    {
        var uri = new Uri(value);
        var credentials = uri.UserInfo.Split(':', 2);

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/')),
            Username = credentials.Length > 0 ? Uri.UnescapeDataString(credentials[0]) : string.Empty,
        };

        if (credentials.Length > 1)
        {
            builder.Password = Uri.UnescapeDataString(credentials[1]);
        }

        return builder.ConnectionString;
    }
}
