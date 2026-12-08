using Microsoft.EntityFrameworkCore;
using Npgsql;
using SouqSmart.Infrastructure.Persistence;

namespace SouqSmart.Tests.S1.Database;

/// <summary>
/// A disposable PostgreSQL database for the persistence tests.
/// <para>
/// It reads <c>SOUQSMART_TEST_DATABASE</c>: a connection string to a **maintenance** database
/// on a throwaway server (for example <c>postgresql://postgres@127.0.0.1:55432/postgres</c>).
/// The fixture creates its own uniquely named database, applies the migrations, and drops it
/// afterwards. It never touches another database.
/// </para>
/// <para>
/// When the variable is missing the fixture fails with an explicit message, so a missing
/// database is reported as "not verified" and never as a silent pass.
/// </para>
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Variable = "SOUQSMART_TEST_DATABASE";

    private string _maintenanceConnectionString = null!;

    private string _databaseName = null!;

    public DbContextOptions<SouqSmartDbContext> Options { get; private set; } = null!;

    public string DatabaseName => _databaseName;

    public async Task InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable(Variable);

        if (string.IsNullOrWhiteSpace(configured))
        {
            throw new InvalidOperationException(
                $"{Variable} is not set. The database tests need a disposable PostgreSQL server; " +
                "run them with --filter Category=Database and the variable pointing at a maintenance database. " +
                "Without it the schema is NOT verified.");
        }

        var builder = new NpgsqlConnectionStringBuilder(configured);
        _maintenanceConnectionString = builder.ConnectionString;
        _databaseName = $"souqsmart_test_{Guid.NewGuid():N}"[..30];

        await using (var connection = new NpgsqlConnection(_maintenanceConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE \"{_databaseName}\"";
            await command.ExecuteNonQueryAsync();
        }

        var databaseBuilder = new NpgsqlConnectionStringBuilder(_maintenanceConnectionString)
        {
            Database = _databaseName,
        };

        Options = new DbContextOptionsBuilder<SouqSmartDbContext>()
            .UseNpgsql(databaseBuilder.ConnectionString)
            .Options;

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();

        await using var connection = new NpgsqlConnection(_maintenanceConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)";
        await command.ExecuteNonQueryAsync();
    }

    public SouqSmartDbContext CreateContext() => new(Options);
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
