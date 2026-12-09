using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class UserAccountConfiguration : IEntityTypeConfiguration<UserAccount>
{
    public void Configure(EntityTypeBuilder<UserAccount> builder)
    {
        builder.ToTable("user_accounts", table =>
        {
            table.HasCheckConstraint("ck_user_accounts_preferred_language", "preferred_language IN ('ar','en')");
            table.HasCheckConstraint("ck_user_accounts_email_lower", "email = lower(email)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Email).HasColumnName("email").HasMaxLength(320).IsRequired();
        builder.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(512);
        builder.Property(x => x.FirstName).HasColumnName("first_name").HasMaxLength(100).IsRequired();
        builder.Property(x => x.LastName).HasColumnName("last_name").HasMaxLength(100).IsRequired();
        builder.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(32);
        builder.Property(x => x.PreferredLanguage).HasColumnName("preferred_language").HasMaxLength(2).IsRequired();
        builder.Property(x => x.AccountType).HasColumnName("account_type").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.EmailVerifiedAt).HasColumnName("email_verified_at");
        builder.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        builder.Property(x => x.DeactivatedAt).HasColumnName("deactivated_at");
        builder.Property(x => x.TwoFactorEnabled).HasColumnName("two_factor_enabled").HasDefaultValue(false);
        builder.Property(x => x.TwoFactorSecretEncrypted).HasColumnName("two_factor_secret_encrypted").HasMaxLength(512);
        builder.Property(x => x.TwoFactorLastUsedStep).HasColumnName("two_factor_last_used_step");
        builder.Property(x => x.FailedLoginCount).HasColumnName("failed_login_count").HasDefaultValue(0);
        builder.Property(x => x.LockoutUntil).HasColumnName("lockout_until");
        builder.Property(x => x.LastLoginAt).HasColumnName("last_login_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.Ignore(x => x.IsEmailVerified);
        builder.Ignore(x => x.DisplayName);

        builder.HasIndex(x => x.Email).IsUnique().HasDatabaseName("ix_user_accounts_email");
        builder.HasIndex(x => x.Phone).IsUnique().HasDatabaseName("ix_user_accounts_phone")
            .HasFilter("phone IS NOT NULL");
        builder.HasIndex(x => x.AccountType).HasDatabaseName("ix_user_accounts_account_type");
        builder.HasIndex(x => x.IsActive).HasDatabaseName("ix_user_accounts_is_active");
    }
}

public sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("roles");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(100).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(100).IsRequired();
        builder.Property(x => x.IsSystem).HasColumnName("is_system").HasDefaultValue(true);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("ix_roles_code");

        builder.HasData(RolesSeed.Rows.Select(row => new RoleSeedData
        {
            Id = row.Id,
            Code = row.Code,
            NameAr = row.NameAr,
            NameEn = row.NameEn,
        }));
    }
}

/// <summary>Shape used only by the migration seed.</summary>
internal sealed class RoleSeedData
{
    public Guid Id { get; init; }

    public string Code { get; init; } = null!;

    public string NameAr { get; init; } = null!;

    public string NameEn { get; init; } = null!;

    public bool IsSystem { get; init; } = true;

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UnixEpoch;
}

public sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("user_roles");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.RoleId).HasColumnName("role_id");
        builder.Property(x => x.AssignedAt).HasColumnName("assigned_at");
        builder.Property(x => x.AssignedBy).HasColumnName("assigned_by");

        builder.HasIndex(x => new { x.UserId, x.RoleId }).IsUnique().HasDatabaseName("ix_user_roles_user_role");
        builder.HasIndex(x => x.RoleId).HasDatabaseName("ix_user_roles_role_id");

        builder.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.AssignedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("sessions");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(64).IsRequired();
        builder.Property(x => x.ActiveRole).HasColumnName("active_role").HasMaxLength(40).IsRequired();
        builder.Property(x => x.ActiveCompanyId).HasColumnName("active_company_id");
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.Property(x => x.LastSeenAt).HasColumnName("last_seen_at");
        builder.Property(x => x.RevokedAt).HasColumnName("revoked_at");
        builder.Property(x => x.RevokedReason).HasColumnName("revoked_reason").HasMaxLength(40);
        builder.Property(x => x.IpHash).HasColumnName("ip_hash").HasMaxLength(64);
        builder.Property(x => x.UserAgent).HasColumnName("user_agent").HasMaxLength(500);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("ix_sessions_token_hash");
        builder.HasIndex(x => new { x.UserId, x.ExpiresAt }).HasDatabaseName("ix_sessions_user_expires");

        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);

        // A-6: the vendor context. A company is never deleted, so `SetNull` only guards a manual
        // database cleanup; the handler re-validates the membership on every request anyway.
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.ActiveCompanyId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(x => x.ActiveCompanyId).HasDatabaseName("ix_sessions_active_company_id");
    }
}

public sealed class VerificationTokenConfiguration : IEntityTypeConfiguration<VerificationToken>
{
    public void Configure(EntityTypeBuilder<VerificationToken> builder)
    {
        builder.ToTable("verification_tokens");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.Purpose).HasColumnName("purpose").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.CodeHash).HasColumnName("code_hash").HasMaxLength(64).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.AttemptCount).HasColumnName("attempt_count").HasDefaultValue(0);
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.Property(x => x.ConsumedAt).HasColumnName("consumed_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.UserId, x.Purpose, x.Status })
            .HasDatabaseName("ix_verification_tokens_user_purpose_status");

        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
