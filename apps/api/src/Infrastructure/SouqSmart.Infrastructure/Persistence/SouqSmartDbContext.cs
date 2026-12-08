using Microsoft.EntityFrameworkCore;

namespace SouqSmart.Infrastructure.Persistence;

public class SouqSmartDbContext(DbContextOptions<SouqSmartDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SouqSmartDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
