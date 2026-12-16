using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

/// <summary>
/// The S6 cluster: carts, cart lines, wishlist rows, coupons and coupon usages. Every invariant the
/// slice proves (INV-20/21/22, RACE-16) is a database constraint created in the same migration.
/// </summary>
public sealed class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.ToTable("carts");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserAccountId).HasColumnName("user_account_id");
        builder.Property(x => x.GuestTokenHash).HasColumnName("guest_token_hash").HasMaxLength(128);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.Property(x => x.CouponId).HasColumnName("coupon_id");
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        // INV-20: exactly one owner (user XOR guest token), and one active cart per user.
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_carts_one_owner",
            "(user_account_id IS NULL) <> (guest_token_hash IS NULL)"));

        builder.HasIndex(x => x.GuestTokenHash).IsUnique()
            .HasDatabaseName("ux_carts_guest_token")
            .HasFilter("guest_token_hash IS NOT NULL");

        builder.HasIndex(x => x.UserAccountId).IsUnique()
            .HasDatabaseName("ux_carts_active_user")
            .HasFilter("status = 'Active' AND user_account_id IS NOT NULL");

        builder.HasIndex(x => new { x.Status, x.ExpiresAt }).HasDatabaseName("ix_carts_status_expires");

        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Coupon>().WithMany().HasForeignKey(x => x.CouponId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> builder)
    {
        builder.ToTable("cart_items");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CartId).HasColumnName("cart_id");
        builder.Property(x => x.SellerOfferId).HasColumnName("seller_offer_id");
        builder.Property(x => x.Quantity).HasColumnName("quantity").HasDefaultValue(1);
        builder.Property(x => x.UnitPriceSnapshot).HasColumnName("unit_price_snapshot").HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.AddedAt).HasColumnName("added_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        // INV-22: one line per (cart, offer), quantity always positive.
        builder.HasIndex(x => new { x.CartId, x.SellerOfferId }).IsUnique()
            .HasDatabaseName("ux_cart_items_cart_offer");
        builder.HasIndex(x => x.SellerOfferId).HasDatabaseName("ix_cart_items_offer");

        builder.ToTable(table => table.HasCheckConstraint("ck_cart_items_quantity", "quantity > 0"));

        builder.HasOne<Cart>().WithMany().HasForeignKey(x => x.CartId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SellerOffer>().WithMany().HasForeignKey(x => x.SellerOfferId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WishlistItemConfiguration : IEntityTypeConfiguration<WishlistItem>
{
    public void Configure(EntityTypeBuilder<WishlistItem> builder)
    {
        builder.ToTable("wishlist_items");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserAccountId).HasColumnName("user_account_id");
        builder.Property(x => x.ProductVariantId).HasColumnName("product_variant_id");
        builder.Property(x => x.PriceWhenAdded).HasColumnName("price_when_added").HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.UserAccountId, x.ProductVariantId }).IsUnique()
            .HasDatabaseName("ux_wishlist_items_user_variant");
        builder.HasIndex(x => x.UserAccountId).HasDatabaseName("ix_wishlist_items_user");

        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductVariant>().WithMany().HasForeignKey(x => x.ProductVariantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CouponConfiguration : IEntityTypeConfiguration<Coupon>
{
    public void Configure(EntityTypeBuilder<Coupon> builder)
    {
        builder.ToTable("coupons");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.DiscountType).HasColumnName("discount_type").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.DiscountValue).HasColumnName("discount_value").HasPrecision(18, 2);
        builder.Property(x => x.MaxDiscountAmount).HasColumnName("max_discount_amount").HasPrecision(18, 2);
        builder.Property(x => x.MinOrderAmount).HasColumnName("min_order_amount").HasPrecision(18, 2).HasDefaultValue(0m);
        builder.Property(x => x.RedeemedCount).HasColumnName("redeemed_count").HasDefaultValue(0);
        builder.Property(x => x.MaxRedemptions).HasColumnName("max_redemptions");
        builder.Property(x => x.MaxPerUser).HasColumnName("max_per_user");
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("ux_coupons_code");
        builder.HasIndex(x => new { x.Status, x.ExpiresAt }).HasDatabaseName("ix_coupons_status_expires");

        builder.ToTable(table => table.HasCheckConstraint(
            "ck_coupons_values",
            "discount_value >= 0 AND min_order_amount >= 0 AND redeemed_count >= 0"
            + " AND (max_discount_amount IS NULL OR max_discount_amount >= 0)"
            + " AND (max_redemptions IS NULL OR max_redemptions >= 0)"
            + " AND (max_per_user IS NULL OR max_per_user >= 0)"
            + " AND (discount_type <> 'Percentage' OR discount_value <= 100)"));
    }
}

public sealed class CouponUsageConfiguration : IEntityTypeConfiguration<CouponUsage>
{
    public void Configure(EntityTypeBuilder<CouponUsage> builder)
    {
        builder.ToTable("coupon_usages");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CouponId).HasColumnName("coupon_id");
        builder.Property(x => x.UserAccountId).HasColumnName("user_account_id");
        builder.Property(x => x.OrderId).HasColumnName("order_id");
        builder.Property(x => x.DiscountAmount).HasColumnName("discount_amount").HasPrecision(18, 2);
        builder.Property(x => x.UsedAt).HasColumnName("used_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        // The idempotency guard for a redemption. The order foreign key arrives with S7, because the
        // orders table does not exist yet; the unique key does not need it.
        builder.HasIndex(x => new { x.CouponId, x.OrderId }).IsUnique()
            .HasDatabaseName("ux_coupon_usages_coupon_order");
        builder.HasIndex(x => new { x.CouponId, x.UserAccountId })
            .HasDatabaseName("ix_coupon_usages_coupon_user");

        builder.ToTable(table => table.HasCheckConstraint(
            "ck_coupon_usages_discount", "discount_amount >= 0"));

        builder.HasOne<Coupon>().WithMany().HasForeignKey(x => x.CouponId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
