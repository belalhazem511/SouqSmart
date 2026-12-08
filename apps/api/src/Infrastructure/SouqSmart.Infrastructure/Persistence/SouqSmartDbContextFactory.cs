using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace SouqSmart.Infrastructure.Persistence;

/// <summary>
/// Lets <c>dotnet ef</c> create the context without booting the API host.
/// Uses the same <c>DATABASE_URL</c> resolution as the application.
/// </summary>
public class SouqSmartDbContextFactory : IDesignTimeDbContextFactory<SouqSmartDbContext>
{
    public SouqSmartDbContext CreateDbContext(string[] args)
    {
        var connectionString = DatabaseConnection.Resolve(new ConfigurationBuilder().Build());
        var options = new DbContextOptionsBuilder<SouqSmartDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new SouqSmartDbContext(options);
    }
}
