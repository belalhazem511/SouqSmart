using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class PropertyTypeConfiguration : IEntityTypeConfiguration<PropertyType>
{
    public void Configure(EntityTypeBuilder<PropertyType> builder)
    {
        builder.ToTable("property_types");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(80).IsRequired();
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(120).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(120).IsRequired();
        builder.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        builder.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("ix_property_types_slug");
    }
}

public sealed class RoomTypeConfiguration : IEntityTypeConfiguration<RoomType>
{
    public void Configure(EntityTypeBuilder<RoomType> builder)
    {
        builder.ToTable("room_types");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(80).IsRequired();
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(120).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(120).IsRequired();
        builder.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        builder.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("ix_room_types_slug");
    }
}

public sealed class QuotationRequestConfiguration : IEntityTypeConfiguration<QuotationRequest>
{
    public void Configure(EntityTypeBuilder<QuotationRequest> builder)
    {
        builder.ToTable("quotation_requests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.RequestNumber).HasColumnName("request_number").HasMaxLength(32).IsRequired();
        builder.Property(x => x.CustomerUserId).HasColumnName("customer_user_id");
        builder.Property(x => x.BusinessProfileId).HasColumnName("business_profile_id");
        builder.Property(x => x.PropertyTypeId).HasColumnName("property_type_id");
        builder.Property(x => x.Governorate).HasColumnName("governorate").HasMaxLength(100).IsRequired();
        builder.Property(x => x.City).HasColumnName("city").HasMaxLength(100).IsRequired();
        builder.Property(x => x.AddressSnapshot).HasColumnName("address_snapshot").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.Description).HasColumnName("description");
        builder.Property(x => x.PreferredStartDate).HasColumnName("preferred_start_date");
        builder.Property(x => x.BudgetMin).HasColumnName("budget_min").HasPrecision(18, 2);
        builder.Property(x => x.BudgetMax).HasColumnName("budget_max").HasPrecision(18, 2);
        builder.Property(x => x.PreferredContactPhone).HasColumnName("preferred_contact_phone").HasMaxLength(40);
        builder.Property(x => x.PreferredContactEmail).HasColumnName("preferred_contact_email").HasMaxLength(200);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.Property(x => x.AcceptedOfferId).HasColumnName("accepted_offer_id");
        builder.Property(x => x.ConvertedOrderId).HasColumnName("converted_order_id");
        builder.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
        builder.Property(x => x.ClosedAt).HasColumnName("closed_at");
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.RequestNumber).IsUnique().HasDatabaseName("ux_quotation_requests_number");
        builder.HasIndex(x => x.AcceptedOfferId).IsUnique().HasFilter("accepted_offer_id IS NOT NULL")
            .HasDatabaseName("ux_quotation_requests_accepted_offer");
        builder.HasIndex(x => x.ConvertedOrderId).IsUnique().HasFilter("converted_order_id IS NOT NULL")
            .HasDatabaseName("ux_quotation_requests_converted_order");
        builder.HasIndex(x => new { x.CustomerUserId, x.CreatedAt }).HasDatabaseName("ix_quotation_requests_customer_created");
        builder.HasIndex(x => new { x.Status, x.ExpiresAt }).HasDatabaseName("ix_quotation_requests_status_expires");

        builder.HasOne<PropertyType>().WithMany().HasForeignKey(x => x.PropertyTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.ConvertedOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<QuotationOffer>().WithMany().HasForeignKey(x => x.AcceptedOfferId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class QuotationRoomConfiguration : IEntityTypeConfiguration<QuotationRoom>
{
    public void Configure(EntityTypeBuilder<QuotationRoom> builder)
    {
        builder.ToTable("quotation_rooms");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.QuotationRequestId).HasColumnName("quotation_request_id");
        builder.Property(x => x.RoomTypeId).HasColumnName("room_type_id");
        builder.Property(x => x.LabelAr).HasColumnName("label_ar").HasMaxLength(120);
        builder.Property(x => x.LabelEn).HasColumnName("label_en").HasMaxLength(120);
        builder.Property(x => x.Quantity).HasColumnName("quantity").HasDefaultValue(1);
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.QuotationRequestId).HasDatabaseName("ix_quotation_rooms_request");
        builder.ToTable(table => table.HasCheckConstraint("ck_quotation_rooms_quantity", "quantity >= 1"));

        builder.HasOne<QuotationRequest>().WithMany().HasForeignKey(x => x.QuotationRequestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<RoomType>().WithMany().HasForeignKey(x => x.RoomTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class QuotationItemConfiguration : IEntityTypeConfiguration<QuotationItem>
{
    public void Configure(EntityTypeBuilder<QuotationItem> builder)
    {
        builder.ToTable("quotation_items");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.QuotationRoomId).HasColumnName("quotation_room_id");
        builder.Property(x => x.ProductVariantId).HasColumnName("product_variant_id");
        builder.Property(x => x.CategoryId).HasColumnName("category_id");
        builder.Property(x => x.PreferredBrandId).HasColumnName("preferred_brand_id");
        builder.Property(x => x.DescriptionAr).HasColumnName("description_ar").HasMaxLength(500).IsRequired();
        builder.Property(x => x.DescriptionEn).HasColumnName("description_en").HasMaxLength(500).IsRequired();
        builder.Property(x => x.Quantity).HasColumnName("quantity").HasDefaultValue(1);
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.QuotationRoomId).HasDatabaseName("ix_quotation_items_room");
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("ck_quotation_items_quantity", "quantity >= 1");
            table.HasCheckConstraint("ck_quotation_items_subject", "product_variant_id IS NOT NULL OR category_id IS NOT NULL");
        });

        builder.HasOne<QuotationRoom>().WithMany().HasForeignKey(x => x.QuotationRoomId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ProductVariant>().WithMany().HasForeignKey(x => x.ProductVariantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Brand>().WithMany().HasForeignKey(x => x.PreferredBrandId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class QuotationRecipientConfiguration : IEntityTypeConfiguration<QuotationRecipient>
{
    public void Configure(EntityTypeBuilder<QuotationRecipient> builder)
    {
        builder.ToTable("quotation_recipients");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.QuotationRequestId).HasColumnName("quotation_request_id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.InvitedAt).HasColumnName("invited_at");
        builder.Property(x => x.RespondedAt).HasColumnName("responded_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.QuotationRequestId, x.CompanyId }).IsUnique()
            .HasDatabaseName("ux_quotation_recipients_request_company");
        builder.HasIndex(x => new { x.CompanyId, x.Status }).HasDatabaseName("ix_quotation_recipients_company_status");

        builder.HasOne<QuotationRequest>().WithMany().HasForeignKey(x => x.QuotationRequestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class QuotationOfferConfiguration : IEntityTypeConfiguration<QuotationOffer>
{
    public void Configure(EntityTypeBuilder<QuotationOffer> builder)
    {
        builder.ToTable("quotation_offers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.QuotationRequestId).HasColumnName("quotation_request_id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.RecipientId).HasColumnName("recipient_id");
        builder.Property(x => x.Version).HasColumnName("version");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Subtotal).HasColumnName("subtotal").HasPrecision(18, 2);
        builder.Property(x => x.DiscountTotal).HasColumnName("discount_total").HasPrecision(18, 2);
        builder.Property(x => x.TaxTotal).HasColumnName("tax_total").HasPrecision(18, 2);
        builder.Property(x => x.ShippingTotal).HasColumnName("shipping_total").HasPrecision(18, 2);
        builder.Property(x => x.TotalAmount).HasColumnName("total_amount").HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.ValidUntil).HasColumnName("valid_until");
        builder.Property(x => x.TermsAr).HasColumnName("terms_ar");
        builder.Property(x => x.TermsEn).HasColumnName("terms_en");
        builder.Property(x => x.DeliveryDays).HasColumnName("delivery_days");
        builder.Property(x => x.InstallationIncluded).HasColumnName("installation_included");
        builder.Property(x => x.PdfFileId).HasColumnName("pdf_file_id");
        builder.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
        builder.Property(x => x.DecidedAt).HasColumnName("decided_at");
        builder.Property(x => x.VersionToken).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.QuotationRequestId, x.CompanyId, x.Version }).IsUnique()
            .HasDatabaseName("ux_quotation_offers_request_company_version");
        builder.HasIndex(x => x.QuotationRequestId).IsUnique().HasFilter("status = 'Accepted'")
            .HasDatabaseName("ux_quotation_offers_one_accepted");
        builder.HasIndex(x => new { x.CompanyId, x.Status }).HasDatabaseName("ix_quotation_offers_company_status");
        builder.HasIndex(x => new { x.QuotationRequestId, x.Status }).HasDatabaseName("ix_quotation_offers_request_status");
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_quotation_offers_totals",
            "subtotal >= 0 AND discount_total >= 0 AND tax_total >= 0 AND shipping_total >= 0 AND total_amount >= 0"));

        builder.HasOne<QuotationRequest>().WithMany().HasForeignKey(x => x.QuotationRequestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<QuotationRecipient>().WithMany().HasForeignKey(x => x.RecipientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.PdfFileId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class QuotationOfferItemConfiguration : IEntityTypeConfiguration<QuotationOfferItem>
{
    public void Configure(EntityTypeBuilder<QuotationOfferItem> builder)
    {
        builder.ToTable("quotation_offer_items");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.QuotationOfferId).HasColumnName("quotation_offer_id");
        builder.Property(x => x.QuotationItemId).HasColumnName("quotation_item_id");
        builder.Property(x => x.ProductVariantId).HasColumnName("product_variant_id");
        builder.Property(x => x.DescriptionAr).HasColumnName("description_ar").HasMaxLength(500).IsRequired();
        builder.Property(x => x.DescriptionEn).HasColumnName("description_en").HasMaxLength(500).IsRequired();
        builder.Property(x => x.Quantity).HasColumnName("quantity");
        builder.Property(x => x.UnitPrice).HasColumnName("unit_price").HasPrecision(18, 2);
        builder.Property(x => x.LineTotal).HasColumnName("line_total").HasPrecision(18, 2);
        builder.Property(x => x.WarrantyMonths).HasColumnName("warranty_months");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.QuotationOfferId).HasDatabaseName("ix_quotation_offer_items_offer");
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("ck_quotation_offer_items_quantity", "quantity > 0");
            table.HasCheckConstraint("ck_quotation_offer_items_price", "unit_price >= 0");
        });

        builder.HasOne<QuotationOffer>().WithMany().HasForeignKey(x => x.QuotationOfferId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<QuotationItem>().WithMany().HasForeignKey(x => x.QuotationItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductVariant>().WithMany().HasForeignKey(x => x.ProductVariantId).OnDelete(DeleteBehavior.Restrict);
    }
}
