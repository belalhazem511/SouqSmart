using Microsoft.EntityFrameworkCore;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence;

public class SouqSmartDbContext(DbContextOptions<SouqSmartDbContext> options) : DbContext(options)
{
    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<VerificationToken> VerificationTokens => Set<VerificationToken>();

    public DbSet<CustomerProfile> CustomerProfiles => Set<CustomerProfile>();

    public DbSet<BusinessProfile> BusinessProfiles => Set<BusinessProfile>();

    public DbSet<Address> Addresses => Set<Address>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<FileAsset> FileAssets => Set<FileAsset>();

    public DbSet<TwoFactorRecoveryCode> TwoFactorRecoveryCodes => Set<TwoFactorRecoveryCode>();

    public DbSet<Company> Companies => Set<Company>();

    public DbSet<CompanyType> CompanyTypes => Set<CompanyType>();

    public DbSet<CompanyMembership> CompanyMemberships => Set<CompanyMembership>();

    public DbSet<CompanyDocument> CompanyDocuments => Set<CompanyDocument>();

    public DbSet<CompanyBadge> CompanyBadges => Set<CompanyBadge>();

    public DbSet<ServiceArea> ServiceAreas => Set<ServiceArea>();

    public DbSet<CompanyApprovalReview> CompanyApprovalReviews => Set<CompanyApprovalReview>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SouqSmartDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }

    /// <summary>
    /// A unique violation becomes the documented business error (G-10) instead of a
    /// raw 500. Every other database failure keeps its original type.
    /// </summary>
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            var mapped = UniqueViolationMapper.Map(exception);

            if (mapped is null)
            {
                throw;
            }

            throw mapped;
        }
    }
}
