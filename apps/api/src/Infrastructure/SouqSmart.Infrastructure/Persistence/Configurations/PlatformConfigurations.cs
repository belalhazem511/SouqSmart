using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("audit_logs");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ActorUserId).HasColumnName("actor_user_id");
        builder.Property(x => x.ActorRole).HasColumnName("actor_role").HasMaxLength(40);
        builder.Property(x => x.Action).HasColumnName("action").HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityType).HasColumnName("entity_type").HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityId).HasColumnName("entity_id").HasMaxLength(100);
        builder.Property(x => x.IpHash).HasColumnName("ip_hash").HasMaxLength(64);
        builder.Property(x => x.UserAgent).HasColumnName("user_agent").HasMaxLength(500);
        builder.Property(x => x.Data).HasColumnName("data").HasColumnType("jsonb");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(x => x.CreatedAt).HasDatabaseName("ix_audit_logs_created_at");
        builder.HasIndex(x => x.ActorUserId).HasDatabaseName("ix_audit_logs_actor_user_id");
    }
}

public sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> builder)
    {
        builder.ToTable("system_settings");

        builder.HasKey(x => x.Key);
        builder.Property(x => x.Key).HasColumnName("key").HasMaxLength(100);
        builder.Property(x => x.ValueJson).HasColumnName("value_json").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        builder.Property(x => x.UpdatedBy).HasColumnName("updated_by");
    }
}

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.Type).HasColumnName("type").HasMaxLength(60).IsRequired();
        builder.Property(x => x.TitleAr).HasColumnName("title_ar").HasMaxLength(200).IsRequired();
        builder.Property(x => x.TitleEn).HasColumnName("title_en").HasMaxLength(200).IsRequired();
        builder.Property(x => x.BodyAr).HasColumnName("body_ar").HasMaxLength(2000).IsRequired();
        builder.Property(x => x.BodyEn).HasColumnName("body_en").HasMaxLength(2000).IsRequired();
        builder.Property(x => x.Link).HasColumnName("link").HasMaxLength(500);
        builder.Property(x => x.IsRead).HasColumnName("is_read").HasDefaultValue(false);
        builder.Property(x => x.ReadAt).HasColumnName("read_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.UserId, x.CreatedAt }).HasDatabaseName("ix_notifications_user_created_at");
        builder.HasIndex(x => x.UserId).HasDatabaseName("ix_notifications_user_unread").HasFilter("NOT is_read");

        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class FileAssetConfiguration : IEntityTypeConfiguration<FileAsset>
{
    public void Configure(EntityTypeBuilder<FileAsset> builder)
    {
        builder.ToTable("file_assets");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.OwnerUserId).HasColumnName("owner_user_id");
        builder.Property(x => x.Purpose).HasColumnName("purpose").HasMaxLength(40).IsRequired();
        builder.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(260).IsRequired();
        builder.Property(x => x.MimeType).HasColumnName("mime_type").HasMaxLength(120).IsRequired();
        builder.Property(x => x.SizeBytes).HasColumnName("size_bytes");
        builder.Property(x => x.Checksum).HasColumnName("checksum").HasMaxLength(128);
        builder.Property(x => x.StorageKey).HasColumnName("storage_key").HasMaxLength(500);
        builder.Property(x => x.ScanStatus).HasColumnName("scan_status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.UploadedAt).HasColumnName("uploaded_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.OwnerUserId).HasDatabaseName("ix_file_assets_owner_user_id");
        builder.HasIndex(x => x.ScanStatus).HasDatabaseName("ix_file_assets_scan_status");
    }
}
