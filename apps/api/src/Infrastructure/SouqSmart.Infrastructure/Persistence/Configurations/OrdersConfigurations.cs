using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.OrderNumber).HasColumnName("order_number").HasMaxLength(32).IsRequired();
        builder.Property(x => x.CustomerUserId).HasColumnName("customer_user_id");
        builder.Property(x => x.CustomerProfileId).HasColumnName("customer_profile_id");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.Subtotal).HasColumnName("subtotal").HasPrecision(18, 2);
        builder.Property(x => x.DiscountTotal).HasColumnName("discount_total").HasPrecision(18, 2);
        builder.Property(x => x.TaxTotal).HasColumnName("tax_total").HasPrecision(18, 2);
        builder.Property(x => x.ShippingTotal).HasColumnName("shipping_total").HasPrecision(18, 2);
        builder.Property(x => x.GrandTotal).HasColumnName("grand_total").HasPrecision(18, 2);
        builder.Property(x => x.CouponId).HasColumnName("coupon_id");
        builder.Property(x => x.CouponCodeSnapshot).HasColumnName("coupon_code_snapshot").HasMaxLength(40);
        builder.Property(x => x.ShippingAddressSnapshot).HasColumnName("shipping_address_snapshot").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.BillingAddressSnapshot).HasColumnName("billing_address_snapshot").HasColumnType("jsonb");
        builder.Property(x => x.CustomerNote).HasColumnName("customer_note").HasMaxLength(1000);
        builder.Property(x => x.PlacedAt).HasColumnName("placed_at");
        builder.Property(x => x.CancelledAt).HasColumnName("cancelled_at");
        builder.Property(x => x.CompletedAt).HasColumnName("completed_at");
        builder.Property(x => x.IdempotencyRecordId).HasColumnName("idempotency_record_id");
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.OrderNumber).IsUnique().HasDatabaseName("ux_orders_number");
        builder.HasIndex(x => new { x.CustomerUserId, x.PlacedAt }).HasDatabaseName("ix_orders_customer_placed");
        builder.HasIndex(x => x.Status).HasDatabaseName("ix_orders_status");
        builder.HasIndex(x => x.PlacedAt).HasDatabaseName("ix_orders_placed");

        builder.HasOne<Coupon>().WithMany().HasForeignKey(x => x.CouponId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IdempotencyRecord>().WithMany().HasForeignKey(x => x.IdempotencyRecordId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CustomerProfile>().WithMany().HasForeignKey(x => x.CustomerProfileId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class VendorOrderConfiguration : IEntityTypeConfiguration<VendorOrder>
{
    public void Configure(EntityTypeBuilder<VendorOrder> builder)
    {
        builder.ToTable("vendor_orders");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.OrderId).HasColumnName("order_id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.VendorOrderNumber).HasColumnName("vendor_order_number").HasMaxLength(40).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.Subtotal).HasColumnName("subtotal").HasPrecision(18, 2);
        builder.Property(x => x.DiscountTotal).HasColumnName("discount_total").HasPrecision(18, 2);
        builder.Property(x => x.TaxTotal).HasColumnName("tax_total").HasPrecision(18, 2);
        builder.Property(x => x.ShippingTotal).HasColumnName("shipping_total").HasPrecision(18, 2);
        builder.Property(x => x.CommissionTotal).HasColumnName("commission_total").HasPrecision(18, 2);
        builder.Property(x => x.VendorPayableTotal).HasColumnName("vendor_payable_total").HasPrecision(18, 2);
        builder.Property(x => x.GrandTotal).HasColumnName("grand_total").HasPrecision(18, 2);
        builder.Property(x => x.FulfillmentType).HasColumnName("fulfillment_type").HasConversion<string>().HasMaxLength(20).HasDefaultValue(FulfillmentType.Vendor);
        builder.Property(x => x.PlacedAt).HasColumnName("placed_at");
        builder.Property(x => x.AcceptedAt).HasColumnName("accepted_at");
        builder.Property(x => x.ShippedAt).HasColumnName("shipped_at");
        builder.Property(x => x.DeliveredAt).HasColumnName("delivered_at");
        builder.Property(x => x.CompletedAt).HasColumnName("completed_at");
        builder.Property(x => x.CancelledAt).HasColumnName("cancelled_at");
        builder.Property(x => x.CancellationReason).HasColumnName("cancellation_reason").HasMaxLength(500);
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.VendorOrderNumber).IsUnique().HasDatabaseName("ux_vendor_orders_number");
        builder.HasIndex(x => new { x.OrderId, x.CompanyId }).IsUnique().HasDatabaseName("ux_vendor_orders_order_company");
        builder.HasIndex(x => new { x.CompanyId, x.PlacedAt }).HasDatabaseName("ix_vendor_orders_company_placed");
        builder.HasIndex(x => x.Status).HasDatabaseName("ix_vendor_orders_status");

        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.OrderId).HasColumnName("order_id");
        builder.Property(x => x.VendorOrderId).HasColumnName("vendor_order_id");
        builder.Property(x => x.SellerOfferId).HasColumnName("seller_offer_id");
        builder.Property(x => x.ProductId).HasColumnName("product_id");
        builder.Property(x => x.ProductVariantId).HasColumnName("product_variant_id");
        builder.Property(x => x.ProductNameAr).HasColumnName("product_name_ar").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ProductNameEn).HasColumnName("product_name_en").HasMaxLength(200).IsRequired();
        builder.Property(x => x.VariantNameAr).HasColumnName("variant_name_ar").HasMaxLength(200).IsRequired();
        builder.Property(x => x.VariantNameEn).HasColumnName("variant_name_en").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Sku).HasColumnName("sku").HasMaxLength(64).IsRequired();
        builder.Property(x => x.AttributesSnapshot).HasColumnName("attributes_snapshot").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.UnitPrice).HasColumnName("unit_price").HasPrecision(18, 2);
        builder.Property(x => x.Quantity).HasColumnName("quantity");
        builder.Property(x => x.DiscountAmount).HasColumnName("discount_amount").HasPrecision(18, 2);
        builder.Property(x => x.TaxRate).HasColumnName("tax_rate").HasPrecision(5, 2);
        builder.Property(x => x.TaxAmount).HasColumnName("tax_amount").HasPrecision(18, 2);
        builder.Property(x => x.CommissionRate).HasColumnName("commission_rate").HasPrecision(5, 2);
        builder.Property(x => x.CommissionAmount).HasColumnName("commission_amount").HasPrecision(18, 2);
        builder.Property(x => x.LineTotal).HasColumnName("line_total").HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(x => x.VendorOrderId).HasDatabaseName("ix_order_items_vendor_order");
        builder.HasIndex(x => x.OrderId).HasDatabaseName("ix_order_items_order");
        builder.HasIndex(x => x.ProductVariantId).HasDatabaseName("ix_order_items_variant");

        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<VendorOrder>().WithMany().HasForeignKey(x => x.VendorOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<SellerOffer>().WithMany().HasForeignKey(x => x.SellerOfferId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        builder.HasOne<ProductVariant>().WithMany().HasForeignKey(x => x.ProductVariantId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
    }
}

public sealed class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> builder)
    {
        builder.ToTable("order_status_history");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.OrderId).HasColumnName("order_id");
        builder.Property(x => x.VendorOrderId).HasColumnName("vendor_order_id");
        builder.Property(x => x.FromStatus).HasColumnName("from_status").HasMaxLength(30).IsRequired();
        builder.Property(x => x.ToStatus).HasColumnName("to_status").HasMaxLength(30).IsRequired();
        builder.Property(x => x.ActorUserId).HasColumnName("actor_user_id");
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(x => new { x.OrderId, x.CreatedAt }).HasDatabaseName("ix_order_status_history_order");
        builder.HasIndex(x => new { x.VendorOrderId, x.CreatedAt }).HasDatabaseName("ix_order_status_history_vendor_order");

        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<VendorOrder>().WithMany().HasForeignKey(x => x.VendorOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
    }
}