using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using SouqSmart.Infrastructure.Configuration;

namespace SouqSmart.Infrastructure.Persistence;

/// <summary>
/// Lets <c>dotnet ef</c> create the context without booting the API host.
/// Loads the same <c>.env</c> file as the application and prefers <c>DIRECT_URL</c> so
/// migrations use the session pooler (or a direct connection) instead of the transaction pooler.
/// </summary>
public class SouqSmartDbContextFactory : IDesignTimeDbContextFactory<SouqSmartDbContext>
{
    public SouqSmartDbContext CreateDbContext(string[] args)
    {
        DotEnvFile.LoadIfPresent();

        var connectionString = DatabaseConnection.ResolveForMigrations(
            new ConfigurationBuilder().Build(),
            onWarning: warning => Console.Error.WriteLine($"[souqsmart] {warning}"));

        var options = new DbContextOptionsBuilder<SouqSmartDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new SouqSmartDbContext(options);
    }
}
