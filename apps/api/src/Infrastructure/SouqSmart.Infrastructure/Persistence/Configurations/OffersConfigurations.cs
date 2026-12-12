using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

/// <summary>
/// The S5 cluster: offers, stock, the stock ledger, reservations, stock alerts and the commission
/// rule read model. Every constraint an S5 race depends on is created in the same migration.
/// </summary>
public sealed class SellerOfferConfiguration : IEntityTypeConfiguration<SellerOffer>
{
    public void Configure(EntityTypeBuilder<SellerOffer> builder)
    {
        builder.ToTable("seller_offers");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ProductId).HasColumnName("product_id");
        builder.Property(x => x.ProductVariantId).HasColumnName("product_variant_id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.Price).HasColumnName("price").HasPrecision(18, 2);
        builder.Property(x => x.CurrencyCode).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.CompareAtPrice).HasColumnName("compare_at_price").HasPrecision(18, 2);
        builder.Property(x => x.MinOrderQuantity).HasColumnName("min_order_quantity").HasDefaultValue(1);
        builder.Property(x => x.MaxOrderQuantity).HasColumnName("max_order_quantity");
        builder.Property(x => x.LeadTimeDays).HasColumnName("lead_time_days").HasDefaultValue(0);
        builder.Property(x => x.LeadTimeMaxDays).HasColumnName("lead_time_max_days");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.CommissionRuleId).HasColumnName("commission_rule_id");
        builder.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        // INV-13: one non-archived offer per variant and company. A retry hits this index, not a
        // second row, and the handler turns it into the contract's 409.
        builder.HasIndex(x => new { x.ProductVariantId, x.CompanyId }).IsUnique()
            .HasDatabaseName("ux_seller_offers_variant_company")
            .HasFilter("archived_at IS NULL");
        builder.HasIndex(x => new { x.CompanyId, x.Status }).HasDatabaseName("ix_seller_offers_company_status");
        builder.HasIndex(x => new { x.ProductId, x.Status }).HasDatabaseName("ix_seller_offers_product_status");
        builder.HasIndex(x => new { x.ProductVariantId, x.Status }).HasDatabaseName("ix_seller_offers_variant_status");

        // The public price order: only active, non-archived offers of a published product count.
        builder.HasIndex(x => new { x.Status, x.Price }).HasDatabaseName("ix_seller_offers_status_price");

        builder.ToTable(table => table.HasCheckConstraint(
            "ck_seller_offers_price",
            "price > 0 AND min_order_quantity >= 1"
            + " AND (compare_at_price IS NULL OR compare_at_price > price)"
            + " AND (max_order_quantity IS NULL OR max_order_quantity >= min_order_quantity)"));

        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductVariant>().WithMany().HasForeignKey(x => x.ProductVariantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CommissionRule>().WithMany().HasForeignKey(x => x.CommissionRuleId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryConfiguration : IEntityTypeConfiguration<Inventory>
{
    public void Configure(EntityTypeBuilder<Inventory> builder)
    {
        builder.ToTable("inventories");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.SellerOfferId).HasColumnName("seller_offer_id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.ProductVariantId).HasColumnName("product_variant_id");
        builder.Property(x => x.QuantityOnHand).HasColumnName("quantity_on_hand").HasDefaultValue(0);
        builder.Property(x => x.QuantityReserved).HasColumnName("quantity_reserved").HasDefaultValue(0);
        builder.Property(x => x.LowStockThreshold).HasColumnName("low_stock_threshold").HasDefaultValue(0);
        builder.Property(x => x.LastCountedAt).HasColumnName("last_counted_at");
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.Ignore(x => x.Available);

        builder.HasIndex(x => x.SellerOfferId).IsUnique().HasDatabaseName("ux_inventories_offer");
        builder.HasIndex(x => x.CompanyId).HasDatabaseName("ix_inventories_company");

        // INV-16: there is no Available column, and the two counters can never contradict each other.
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_inventories_quantities",
            "quantity_on_hand >= 0 AND quantity_reserved >= 0"
            + " AND quantity_reserved <= quantity_on_hand AND low_stock_threshold >= 0"));

        builder.HasOne<SellerOffer>().WithMany().HasForeignKey(x => x.SellerOfferId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductVariant>().WithMany().HasForeignKey(x => x.ProductVariantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryTransactionConfiguration : IEntityTypeConfiguration<InventoryTransaction>
{
    public void Configure(EntityTypeBuilder<InventoryTransaction> builder)
    {
        builder.ToTable("inventory_transactions");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.InventoryId).HasColumnName("inventory_id");
        builder.Property(x => x.SellerOfferId).HasColumnName("seller_offer_id");
        builder.Property(x => x.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.QuantityDelta).HasColumnName("quantity_delta").IsRequired();
        builder.Property(x => x.QuantityAfter).HasColumnName("quantity_after").IsRequired();
        builder.Property(x => x.QuantityReleased).HasColumnName("quantity_released").HasDefaultValue(0);
        builder.Property(x => x.ReferenceType).HasColumnName("reference_type").HasMaxLength(40);
        builder.Property(x => x.ReferenceId).HasColumnName("reference_id");
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(x => x.ActorUserId).HasColumnName("actor_user_id");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(x => new { x.InventoryId, x.CreatedAt }).HasDatabaseName("ix_inventory_transactions_inventory");
        builder.HasIndex(x => new { x.SellerOfferId, x.CreatedAt }).HasDatabaseName("ix_inventory_transactions_offer");
        builder.HasIndex(x => new { x.ReferenceType, x.ReferenceId }).HasDatabaseName("ix_inventory_transactions_reference");

        builder.HasOne<Inventory>().WithMany().HasForeignKey(x => x.InventoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SellerOffer>().WithMany().HasForeignKey(x => x.SellerOfferId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InventoryReservationConfiguration : IEntityTypeConfiguration<InventoryReservation>
{
    public void Configure(EntityTypeBuilder<InventoryReservation> builder)
    {
        builder.ToTable("inventory_reservations");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.InventoryId).HasColumnName("inventory_id");
        builder.Property(x => x.SellerOfferId).HasColumnName("seller_offer_id");
        builder.Property(x => x.Quantity).HasColumnName("quantity");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(100);
        builder.Property(x => x.SettledAt).HasColumnName("settled_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.InventoryId, x.Status, x.ExpiresAt })
            .HasDatabaseName("ix_inventory_reservations_inventory_status");

        // A-8: the expiry sweep claims only active holds that are due.
        builder.HasIndex(x => x.ExpiresAt)
            .HasDatabaseName("ix_inventory_reservations_expires_active")
            .HasFilter("status = 'Active'");

        builder.HasIndex(x => x.IdempotencyKey).IsUnique()
            .HasDatabaseName("ux_inventory_reservations_idempotency")
            .HasFilter("idempotency_key IS NOT NULL");

        builder.ToTable(table => table.HasCheckConstraint(
            "ck_inventory_reservations_quantity",
            "quantity > 0"));

        builder.HasOne<Inventory>().WithMany().HasForeignKey(x => x.InventoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SellerOffer>().WithMany().HasForeignKey(x => x.SellerOfferId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockAlertConfiguration : IEntityTypeConfiguration<StockAlert>
{
    public void Configure(EntityTypeBuilder<StockAlert> builder)
    {
        builder.ToTable("stock_alerts");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.SellerOfferId).HasColumnName("seller_offer_id");
        builder.Property(x => x.UserAccountId).HasColumnName("user_account_id");
        builder.Property(x => x.Email).HasColumnName("email").HasMaxLength(320);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.NotifiedAt).HasColumnName("notified_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.SellerOfferId, x.Status }).HasDatabaseName("ix_stock_alerts_offer_status");
        builder.HasIndex(x => new { x.SellerOfferId, x.UserAccountId }).IsUnique()
            .HasDatabaseName("ux_stock_alerts_offer_user")
            .HasFilter("user_account_id IS NOT NULL");
        builder.HasIndex(x => new { x.SellerOfferId, x.Email }).IsUnique()
            .HasDatabaseName("ux_stock_alerts_offer_email")
            .HasFilter("email IS NOT NULL");

        builder.ToTable(table => table.HasCheckConstraint(
            "ck_stock_alerts_one_contact",
            "(user_account_id IS NULL) <> (email IS NULL)"));

        builder.HasOne<SellerOffer>().WithMany().HasForeignKey(x => x.SellerOfferId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CommissionRuleConfiguration : IEntityTypeConfiguration<CommissionRule>
{
    public void Configure(EntityTypeBuilder<CommissionRule> builder)
    {
        builder.ToTable("commission_rules");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(150).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(150).IsRequired();
        builder.Property(x => x.Rate).HasColumnName("rate").HasPrecision(5, 4);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        builder.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("ux_commission_rules_code");
        builder.HasIndex(x => new { x.Status, x.EffectiveFrom }).HasDatabaseName("ix_commission_rules_status");

        builder.ToTable(table => table.HasCheckConstraint(
            "ck_commission_rules_rate",
            "rate >= 0 AND rate <= 1"));
    }
}
