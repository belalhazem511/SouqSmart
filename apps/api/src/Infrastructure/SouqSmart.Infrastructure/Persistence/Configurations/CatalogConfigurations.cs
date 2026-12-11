using Attribute = SouqSmart.Domain.Entities.Attribute;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

/// <summary>
/// The catalog cluster (S3): snake_case tables, the indexes the filtering contract needs
/// (GIN `jsonb_path_ops`, trigram on the normalized search column) and the two partial uniques
/// of INV-12.
/// </summary>
public sealed class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public void Configure(EntityTypeBuilder<Brand> builder)
    {
        builder.ToTable("brands");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(160).IsRequired();
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(150).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(150).IsRequired();
        builder.Property(x => x.DescriptionAr).HasColumnName("description_ar");
        builder.Property(x => x.DescriptionEn).HasColumnName("description_en");
        builder.Property(x => x.LogoFileId).HasColumnName("logo_file_id");
        builder.Property(x => x.IsVerified).HasColumnName("is_verified").HasDefaultValue(false);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        builder.Property(x => x.SearchText).HasColumnName("search_text").HasMaxLength(400).IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.Ignore(x => x.IsPubliclyVisible);

        builder.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("ix_brands_slug");
        builder.HasIndex(x => x.Status).HasDatabaseName("ix_brands_status");
        builder.HasIndex(x => x.SearchText)
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops")
            .HasDatabaseName("ix_brands_search_text_trgm");

        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.LogoFileId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ParentId).HasColumnName("parent_id");
        builder.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(160).IsRequired();
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(150).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(150).IsRequired();
        builder.Property(x => x.DescriptionAr).HasColumnName("description_ar");
        builder.Property(x => x.DescriptionEn).HasColumnName("description_en");
        builder.Property(x => x.IconFileId).HasColumnName("icon_file_id");
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
        builder.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        builder.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        builder.Property(x => x.SearchText).HasColumnName("search_text").HasMaxLength(400).IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.Ignore(x => x.IsPubliclyVisible);

        builder.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("ix_categories_slug");
        builder.HasIndex(x => new { x.ParentId, x.SortOrder }).HasDatabaseName("ix_categories_parent_sort");
        builder.HasIndex(x => x.SearchText)
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops")
            .HasDatabaseName("ix_categories_search_text_trgm");

        builder.HasOne<Category>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.IconFileId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AttributeConfiguration : IEntityTypeConfiguration<Attribute>
{
    public void Configure(EntityTypeBuilder<Attribute> builder)
    {
        builder.ToTable("attributes");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(60).IsRequired();
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(150).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(150).IsRequired();
        builder.Property(x => x.DataType).HasColumnName("data_type").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(30);
        builder.Property(x => x.IsFilterable).HasColumnName("is_filterable").HasDefaultValue(false);
        builder.Property(x => x.IsRequired).HasColumnName("is_required").HasDefaultValue(false);
        builder.Property(x => x.IsVariantAxis).HasColumnName("is_variant_axis").HasDefaultValue(false);
        builder.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.Ignore(x => x.IsPubliclyVisible);

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("ix_attributes_code");
        builder.HasIndex(x => new { x.IsFilterable, x.IsActive }).HasDatabaseName("ix_attributes_filterable_active");
    }
}

public sealed class AttributeValueConfiguration : IEntityTypeConfiguration<AttributeValue>
{
    public void Configure(EntityTypeBuilder<AttributeValue> builder)
    {
        builder.ToTable("attribute_values");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.AttributeId).HasColumnName("attribute_id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(60).IsRequired();
        builder.Property(x => x.ValueAr).HasColumnName("value_ar").HasMaxLength(150).IsRequired();
        builder.Property(x => x.ValueEn).HasColumnName("value_en").HasMaxLength(150).IsRequired();
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
        builder.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.AttributeId, x.Code }).IsUnique()
            .HasDatabaseName("ix_attribute_values_attribute_code");
        builder.HasIndex(x => new { x.AttributeId, x.SortOrder }).HasDatabaseName("ix_attribute_values_attribute_sort");

        builder.HasOne<Attribute>().WithMany().HasForeignKey(x => x.AttributeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CategoryAttributeConfiguration : IEntityTypeConfiguration<CategoryAttribute>
{
    public void Configure(EntityTypeBuilder<CategoryAttribute> builder)
    {
        builder.ToTable("category_attributes");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CategoryId).HasColumnName("category_id");
        builder.Property(x => x.AttributeId).HasColumnName("attribute_id");
        builder.Property(x => x.IsRequired).HasColumnName("is_required").HasDefaultValue(false);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.CategoryId, x.AttributeId }).IsUnique()
            .HasDatabaseName("ix_category_attributes_category_attribute");
        builder.HasIndex(x => x.AttributeId).HasDatabaseName("ix_category_attributes_attribute_id");

        builder.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Attribute>().WithMany().HasForeignKey(x => x.AttributeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ShortDescriptionAr).HasColumnName("short_description_ar").HasMaxLength(500);
        builder.Property(x => x.ShortDescriptionEn).HasColumnName("short_description_en").HasMaxLength(500);
        builder.Property(x => x.DescriptionAr).HasColumnName("description_ar");
        builder.Property(x => x.DescriptionEn).HasColumnName("description_en");
        builder.Property(x => x.BrandId).HasColumnName("brand_id");
        builder.Property(x => x.CategoryId).HasColumnName("category_id");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.SubmittedByCompanyId).HasColumnName("submitted_by_company_id");
        builder.Property(x => x.ApprovedBy).HasColumnName("approved_by");
        builder.Property(x => x.ApprovedAt).HasColumnName("approved_at");
        builder.Property(x => x.RejectionReason).HasColumnName("rejection_reason").HasMaxLength(500);
        builder.Property(x => x.PublishedAt).HasColumnName("published_at");
        builder.Property(x => x.IsFeatured).HasColumnName("is_featured").HasDefaultValue(false);
        builder.Property(x => x.RatingAverage).HasColumnName("rating_average").HasColumnType("numeric(3,2)").HasDefaultValue(0m);
        builder.Property(x => x.RatingCount).HasColumnName("rating_count").HasDefaultValue(0);
        builder.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        builder.Property(x => x.SearchText).HasColumnName("search_text").HasMaxLength(400).IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.Ignore(x => x.IsPubliclyVisible);

        builder.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("ix_products_slug");
        builder.HasIndex(x => new { x.CategoryId, x.Status, x.PublishedAt })
            .HasDatabaseName("ix_products_category_status_published");
        builder.HasIndex(x => x.BrandId).HasDatabaseName("ix_products_brand_id");
        builder.HasIndex(x => x.Status).HasDatabaseName("ix_products_status");
        builder.HasIndex(x => x.IsFeatured).HasDatabaseName("ix_products_is_featured");
        builder.HasIndex(x => x.SubmittedByCompanyId).HasDatabaseName("ix_products_submitted_by_company_id");
        builder.HasIndex(x => x.SearchText)
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops")
            .HasDatabaseName("ix_products_search_text_trgm");

        // INV-10 + OD-17 at the database level: a published row must be complete in both languages.
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_products_published_complete",
            "status <> 'Published' OR (published_at IS NOT NULL"
            + " AND length(btrim(name_ar)) > 0 AND length(btrim(name_en)) > 0"
            + " AND short_description_ar IS NOT NULL AND short_description_en IS NOT NULL"
            + " AND description_ar IS NOT NULL AND description_en IS NOT NULL)"));

        builder.HasOne<Brand>().WithMany().HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.SubmittedByCompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ApprovedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.ToTable("product_variants");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ProductId).HasColumnName("product_id");
        builder.Property(x => x.Sku).HasColumnName("sku").HasMaxLength(64).IsRequired();
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Barcode).HasColumnName("barcode").HasMaxLength(64);
        builder.Property(x => x.Attributes).HasColumnName("attributes").HasColumnType("jsonb").IsRequired()
            .HasDefaultValueSql("'{}'::jsonb");
        builder.Property(x => x.WeightGrams).HasColumnName("weight_grams");
        builder.Property(x => x.LengthMm).HasColumnName("length_mm");
        builder.Property(x => x.WidthMm).HasColumnName("width_mm");
        builder.Property(x => x.HeightMm).HasColumnName("height_mm");
        builder.Property(x => x.IsDefault).HasColumnName("is_default").HasDefaultValue(false);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.Ignore(x => x.IsPubliclyVisible);

        builder.HasIndex(x => x.Sku).IsUnique().HasDatabaseName("ix_product_variants_sku");
        builder.HasIndex(x => x.Barcode).IsUnique()
            .HasDatabaseName("ix_product_variants_barcode")
            .HasFilter("barcode IS NOT NULL");
        // INV-12: one default variant per product, among the live rows only.
        builder.HasIndex(x => x.ProductId).IsUnique()
            .HasDatabaseName("ux_product_variants_default")
            .HasFilter("is_default AND archived_at IS NULL");
        builder.HasIndex(x => new { x.ProductId, x.Status }).HasDatabaseName("ix_product_variants_product_status");
        // ADR-12: containment filters on the OD-44 jsonb column.
        builder.HasIndex(x => x.Attributes)
            .HasMethod("gin")
            .HasOperators("jsonb_path_ops")
            .HasDatabaseName("ix_product_variants_attributes_gin");

        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductMediaConfiguration : IEntityTypeConfiguration<ProductMedia>
{
    public void Configure(EntityTypeBuilder<ProductMedia> builder)
    {
        builder.ToTable("product_media");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ProductId).HasColumnName("product_id");
        builder.Property(x => x.FileAssetId).HasColumnName("file_asset_id");
        builder.Property(x => x.MediaType).HasColumnName("media_type").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
        builder.Property(x => x.AltAr).HasColumnName("alt_ar").HasMaxLength(300);
        builder.Property(x => x.AltEn).HasColumnName("alt_en").HasMaxLength(300);
        builder.Property(x => x.IsPrimary).HasColumnName("is_primary").HasDefaultValue(false);
        builder.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.Ignore(x => x.IsPubliclyVisible);

        // INV-12: one primary image per product, among the live rows only.
        builder.HasIndex(x => x.ProductId).IsUnique()
            .HasDatabaseName("ux_product_media_primary")
            .HasFilter("is_primary AND archived_at IS NULL");
        builder.HasIndex(x => new { x.ProductId, x.SortOrder }).HasDatabaseName("ix_product_media_product_sort");

        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.FileAssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

