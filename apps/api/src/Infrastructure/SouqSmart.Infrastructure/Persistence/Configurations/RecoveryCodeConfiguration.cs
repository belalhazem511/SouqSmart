using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class RecoveryCodeConfiguration : IEntityTypeConfiguration<TwoFactorRecoveryCode>
{
    public void Configure(EntityTypeBuilder<TwoFactorRecoveryCode> builder)
    {
        builder.ToTable("two_factor_recovery_codes");

        builder.HasKey(code => code.Id);
        builder.Property(code => code.Id).HasColumnName("id");
        builder.Property(code => code.UserId).HasColumnName("user_id");
        builder.Property(code => code.CodeHash).HasColumnName("code_hash").HasMaxLength(64).IsRequired();
        builder.Property(code => code.CreatedAt).HasColumnName("created_at");
        builder.Property(code => code.ConsumedAt).HasColumnName("consumed_at");

        builder.Ignore(code => code.IsUnused);

        builder.HasIndex(code => new { code.UserId, code.CodeHash })
            .IsUnique()
            .HasDatabaseName("ux_two_factor_recovery_codes_user_hash");

        builder.HasIndex(code => code.UserId)
            .HasDatabaseName("ix_two_factor_recovery_codes_user_id")
            .HasFilter("consumed_at IS NULL");

        builder.HasOne<UserAccount>().WithMany().HasForeignKey(code => code.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
