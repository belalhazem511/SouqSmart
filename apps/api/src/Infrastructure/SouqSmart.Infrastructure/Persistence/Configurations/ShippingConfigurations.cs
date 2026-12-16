using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.ToTable("shipments");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ShipmentNumber).HasColumnName("shipment_number").HasMaxLength(32).IsRequired();
        builder.Property(x => x.VendorOrderId).HasColumnName("vendor_order_id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.Carrier).HasColumnName("carrier").HasMaxLength(100).IsRequired();
        builder.Property(x => x.TrackingNumber).HasColumnName("tracking_number").HasMaxLength(120);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ShippingAddressSnapshot).HasColumnName("shipping_address_snapshot").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.ShippedAt).HasColumnName("shipped_at");
        builder.Property(x => x.DeliveredAt).HasColumnName("delivered_at");
        builder.Property(x => x.EstimatedDeliveryAt).HasColumnName("estimated_delivery_at");
        builder.Property(x => x.ProofOfDeliveryFileId).HasColumnName("proof_of_delivery_file_id");
        builder.Property(x => x.FailureReason).HasColumnName("failure_reason").HasMaxLength(500);
        builder.Property(x => x.ReshippedFromId).HasColumnName("reshipped_from_id");
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.ShipmentNumber).IsUnique().HasDatabaseName("ux_shipments_number");
        builder.HasIndex(x => x.TrackingNumber).IsUnique().HasDatabaseName("ux_shipments_tracking").HasFilter("tracking_number IS NOT NULL");
        builder.HasIndex(x => x.VendorOrderId).HasDatabaseName("ix_shipments_vendor_order");
        builder.HasIndex(x => new { x.CompanyId, x.Status }).HasDatabaseName("ix_shipments_company_status");

        builder.HasOne<VendorOrder>().WithMany().HasForeignKey(x => x.VendorOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.ProofOfDeliveryFileId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Shipment>().WithMany().HasForeignKey(x => x.ReshippedFromId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ShippingRateConfiguration : IEntityTypeConfiguration<ShippingRate>
{
    public void Configure(EntityTypeBuilder<ShippingRate> builder)
    {
        builder.ToTable("shipping_rates");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Governorate).HasColumnName("governorate").HasMaxLength(100).IsRequired();
        builder.Property(x => x.City).HasColumnName("city").HasMaxLength(100).HasDefaultValue("");
        builder.Property(x => x.Method).HasColumnName("method").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.BaseFee).HasColumnName("base_fee").HasPrecision(18, 2);
        builder.Property(x => x.PerKgFee).HasColumnName("per_kg_fee").HasPrecision(18, 2);
        builder.Property(x => x.FreeAbove).HasColumnName("free_above").HasPrecision(18, 2);
        builder.Property(x => x.MinDays).HasColumnName("min_days").HasDefaultValue((short)1);
        builder.Property(x => x.MaxDays).HasColumnName("max_days").HasDefaultValue((short)3);
        builder.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        builder.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        builder.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.Governorate, x.City, x.Method, x.EffectiveFrom }).IsUnique().HasDatabaseName("ux_shipping_rates_area_method");
        builder.HasIndex(x => new { x.Governorate, x.City, x.IsActive }).HasDatabaseName("ix_shipping_rates_area_active");
    }
}