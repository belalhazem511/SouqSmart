using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class ServiceProviderConfiguration : IEntityTypeConfiguration<ServiceProvider>
{
    public void Configure(EntityTypeBuilder<ServiceProvider> builder)
    {
        builder.ToTable("service_providers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.ContactEmail).HasColumnName("contact_email").HasMaxLength(320).IsRequired();
        builder.Property(x => x.ContactPhone).HasColumnName("contact_phone").HasMaxLength(32).IsRequired();
        builder.Property(x => x.CoverageGovernorates).HasColumnName("coverage_governorates").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.IsVerified).HasColumnName("is_verified").HasDefaultValue(false);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.RatingAverage).HasColumnName("rating_average").HasPrecision(3, 2).HasDefaultValue(0m);
        builder.Property(x => x.RatingCount).HasColumnName("rating_count").HasDefaultValue(0);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.Type, x.Status }).HasDatabaseName("ix_service_providers_type_status");
        builder.HasIndex(x => x.CompanyId).HasDatabaseName("ix_service_providers_company_id");
        builder.HasIndex(x => x.UserId).IsUnique().HasFilter("user_id IS NOT NULL")
            .HasDatabaseName("ux_service_providers_user_id");
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_service_providers_company", "type <> 'Company' OR company_id IS NOT NULL"));

        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InstallationRequestConfiguration : IEntityTypeConfiguration<InstallationRequest>
{
    public void Configure(EntityTypeBuilder<InstallationRequest> builder)
    {
        builder.ToTable("installation_requests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.RequestNumber).HasColumnName("request_number").HasMaxLength(32).IsRequired();
        builder.Property(x => x.OrderId).HasColumnName("order_id");
        builder.Property(x => x.VendorOrderId).HasColumnName("vendor_order_id");
        builder.Property(x => x.CustomerUserId).HasColumnName("customer_user_id");
        builder.Property(x => x.ServiceProviderId).HasColumnName("service_provider_id");
        builder.Property(x => x.AddressSnapshot).HasColumnName("address_snapshot").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.OrderItemIds).HasColumnName("order_item_ids").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.OpenItemSetKey).HasColumnName("open_item_set_key").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ProductSummary).HasColumnName("product_summary").HasMaxLength(500).IsRequired();
        builder.Property(x => x.ContactName).HasColumnName("contact_name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ContactPhone).HasColumnName("contact_phone").HasMaxLength(32).IsRequired();
        builder.Property(x => x.PreferredWindows).HasColumnName("preferred_windows").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.RequestedDate).HasColumnName("requested_date");
        builder.Property(x => x.ScheduledAt).HasColumnName("scheduled_at");
        builder.Property(x => x.CompletedAt).HasColumnName("completed_at");
        builder.Property(x => x.Price).HasColumnName("price").HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3);
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(1000);
        builder.Property(x => x.AccessNotes).HasColumnName("access_notes").HasMaxLength(1000);
        builder.Property(x => x.SignatureFileAssetId).HasColumnName("signature_file_asset_id");
        builder.Property(x => x.CustomerPhotoFileIds).HasColumnName("customer_photo_file_ids").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.Rating).HasColumnName("rating");
        builder.Property(x => x.CustomerComment).HasColumnName("customer_comment").HasMaxLength(2000);
        builder.Property(x => x.FailureReason).HasColumnName("failure_reason").HasMaxLength(1000);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.RequestNumber).IsUnique().HasDatabaseName("ux_installation_requests_number");
        builder.HasIndex(x => new { x.CustomerUserId, x.CreatedAt })
            .HasDatabaseName("ix_installation_requests_customer_created");
        builder.HasIndex(x => new { x.ServiceProviderId, x.Status })
            .HasDatabaseName("ix_installation_requests_provider_status");
        builder.HasIndex(x => x.OrderId).HasDatabaseName("ix_installation_requests_order_id");
        builder.HasIndex(x => new { x.CustomerUserId, x.OpenItemSetKey }).IsUnique()
            .HasFilter("status IN ('Requested', 'Assigned', 'Scheduled', 'InProgress')")
            .HasDatabaseName("ux_installation_requests_open_item_set");
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_installation_requests_rating", "rating IS NULL OR (rating >= 1 AND rating <= 5)"));

        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VendorOrder>().WithMany().HasForeignKey(x => x.VendorOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ServiceProvider>().WithMany().HasForeignKey(x => x.ServiceProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.SignatureFileAssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InstallationAppointmentConfiguration : IEntityTypeConfiguration<InstallationAppointment>
{
    public void Configure(EntityTypeBuilder<InstallationAppointment> builder)
    {
        builder.ToTable("installation_appointments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.InstallationRequestId).HasColumnName("installation_request_id");
        builder.Property(x => x.ServiceProviderId).HasColumnName("service_provider_id");
        builder.Property(x => x.ScheduledStart).HasColumnName("scheduled_start");
        builder.Property(x => x.ScheduledEnd).HasColumnName("scheduled_end");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.TechnicianName).HasColumnName("technician_name").HasMaxLength(200);
        builder.Property(x => x.CompletionNotes).HasColumnName("completion_notes").HasMaxLength(1000);
        builder.Property(x => x.EvidenceFileId).HasColumnName("evidence_file_id");
        builder.Property(x => x.RescheduledFromId).HasColumnName("rescheduled_from_id");
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(1000);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.InstallationRequestId).HasDatabaseName("ix_installation_appointments_request_id");
        builder.HasIndex(x => new { x.ServiceProviderId, x.ScheduledStart })
            .HasDatabaseName("ix_installation_appointments_provider_start");
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_installation_appointments_window", "scheduled_end > scheduled_start"));

        builder.HasOne<InstallationRequest>().WithMany().HasForeignKey(x => x.InstallationRequestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ServiceProvider>().WithMany().HasForeignKey(x => x.ServiceProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.EvidenceFileId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InstallationAppointment>().WithMany().HasForeignKey(x => x.RescheduledFromId).OnDelete(DeleteBehavior.Restrict);
    }
}
