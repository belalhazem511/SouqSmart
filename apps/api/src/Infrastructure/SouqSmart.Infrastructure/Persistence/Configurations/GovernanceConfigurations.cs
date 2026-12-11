using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

/// <summary>
/// The S4 governance cluster: one table per review/request/job/rule plus the compatibility
/// projection. Every constraint that an S4 race depends on is created here, in this slice.
/// </summary>
public sealed class ProductReviewRequestConfiguration : IEntityTypeConfiguration<ProductReviewRequest>
{
    public void Configure(EntityTypeBuilder<ProductReviewRequest> builder)
    {
        builder.ToTable("product_review_requests");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ProductId).HasColumnName("product_id");
        builder.Property(x => x.SubmittedByUserId).HasColumnName("submitted_by_user_id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Revision).HasColumnName("revision").IsRequired();
        builder.Property(x => x.ReviewNotes).HasColumnName("review_notes");
        builder.Property(x => x.Snapshot).HasColumnName("snapshot").HasColumnType("jsonb").IsRequired()
            .HasDefaultValueSql("'{}'::jsonb");
        builder.Property(x => x.SnapshotHash).HasColumnName("snapshot_hash").HasMaxLength(64).IsRequired();
        builder.Property(x => x.ReviewedBy).HasColumnName("reviewed_by");
        builder.Property(x => x.ReviewedAt).HasColumnName("reviewed_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        // One row per revision; a resubmission is a new revision, never an edit (contract §12).
        builder.HasIndex(x => new { x.ProductId, x.Revision }).IsUnique()
            .HasDatabaseName("ix_product_review_requests_product_revision");
        builder.HasIndex(x => new { x.Status, x.CreatedAt }).HasDatabaseName("ix_product_review_requests_status_created");
        builder.HasIndex(x => new { x.CompanyId, x.Status }).HasDatabaseName("ix_product_review_requests_company_status");

        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.SubmittedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BrandRequestConfiguration : IEntityTypeConfiguration<BrandRequest>
{
    public void Configure(EntityTypeBuilder<BrandRequest> builder)
    {
        builder.ToTable("brand_requests");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.RequestedByCompanyId).HasColumnName("requested_by_company_id");
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(150).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(150).IsRequired();
        builder.Property(x => x.LogoFileId).HasColumnName("logo_file_id");
        builder.Property(x => x.Website).HasColumnName("website").HasMaxLength(300);
        builder.Property(x => x.Note).HasColumnName("note");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ReviewedBy).HasColumnName("reviewed_by");
        builder.Property(x => x.ReviewedAt).HasColumnName("reviewed_at");
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(x => x.CreatedBrandId).HasColumnName("created_brand_id");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.Status, x.CreatedAt }).HasDatabaseName("ix_brand_requests_status_created");
        builder.HasIndex(x => x.RequestedByCompanyId).HasDatabaseName("ix_brand_requests_company");
        builder.HasIndex(x => x.CreatedBrandId).IsUnique()
            .HasDatabaseName("ux_brand_requests_created_brand")
            .HasFilter("created_brand_id IS NOT NULL");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.RequestedByCompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.LogoFileId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Brand>().WithMany().HasForeignKey(x => x.CreatedBrandId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CategoryRequestConfiguration : IEntityTypeConfiguration<CategoryRequest>
{
    public void Configure(EntityTypeBuilder<CategoryRequest> builder)
    {
        builder.ToTable("category_requests");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.RequestedByCompanyId).HasColumnName("requested_by_company_id");
        builder.Property(x => x.ParentCategoryId).HasColumnName("parent_category_id");
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(150).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(150).IsRequired();
        builder.Property(x => x.DescriptionAr).HasColumnName("description_ar");
        builder.Property(x => x.DescriptionEn).HasColumnName("description_en");
        builder.Property(x => x.IconFileId).HasColumnName("icon_file_id");
        builder.Property(x => x.Note).HasColumnName("note");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ReviewedBy).HasColumnName("reviewed_by");
        builder.Property(x => x.ReviewedAt).HasColumnName("reviewed_at");
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(x => x.CreatedCategoryId).HasColumnName("created_category_id");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.Status, x.CreatedAt }).HasDatabaseName("ix_category_requests_status_created");
        builder.HasIndex(x => x.RequestedByCompanyId).HasDatabaseName("ix_category_requests_company");
        builder.HasIndex(x => x.CreatedCategoryId).IsUnique()
            .HasDatabaseName("ux_category_requests_created_category")
            .HasFilter("created_category_id IS NOT NULL");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.RequestedByCompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Category>().WithMany().HasForeignKey(x => x.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Category>().WithMany().HasForeignKey(x => x.CreatedCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.IconFileId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductImportJobConfiguration : IEntityTypeConfiguration<ProductImportJob>
{
    public void Configure(EntityTypeBuilder<ProductImportJob> builder)
    {
        builder.ToTable("product_import_jobs");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.UploadedByUserId).HasColumnName("uploaded_by_user_id");
        builder.Property(x => x.FileAssetId).HasColumnName("file_asset_id");
        builder.Property(x => x.Format).HasColumnName("format").HasMaxLength(10).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.TotalRows).HasColumnName("total_rows").HasDefaultValue(0);
        builder.Property(x => x.ValidRows).HasColumnName("valid_rows").HasDefaultValue(0);
        builder.Property(x => x.ErrorRows).HasColumnName("error_rows").HasDefaultValue(0);
        builder.Property(x => x.AppliedRows).HasColumnName("applied_rows").HasDefaultValue(0);
        builder.Property(x => x.FailedRows).HasColumnName("failed_rows").HasDefaultValue(0);
        builder.Property(x => x.ValidationSummary).HasColumnName("validation_summary").HasColumnType("jsonb").IsRequired()
            .HasDefaultValueSql("'{}'::jsonb");
        builder.Property(x => x.ConfirmedAt).HasColumnName("confirmed_at");
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.CompanyId, x.Status }).HasDatabaseName("ix_product_import_jobs_company_status");
        builder.HasIndex(x => x.ExpiresAt).HasDatabaseName("ix_product_import_jobs_expires_at");

        builder.ToTable(table => table.HasCheckConstraint(
            "ck_product_import_jobs_counts",
            "total_rows >= 0 AND valid_rows >= 0 AND error_rows >= 0 AND applied_rows >= 0 AND failed_rows >= 0"));

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UploadedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.FileAssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CompatibilityRuleConfiguration : IEntityTypeConfiguration<CompatibilityRule>
{
    public void Configure(EntityTypeBuilder<CompatibilityRule> builder)
    {
        builder.ToTable("compatibility_rules");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.SourceProductId).HasColumnName("source_product_id");
        builder.Property(x => x.TargetProductId).HasColumnName("target_product_id");
        builder.Property(x => x.Result).HasColumnName("result").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ConditionTextAr).HasColumnName("condition_text_ar");
        builder.Property(x => x.ConditionTextEn).HasColumnName("condition_text_en");
        builder.Property(x => x.EvidenceType).HasColumnName("evidence_type").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.EvidenceReference).HasColumnName("evidence_reference").HasMaxLength(500).IsRequired();
        builder.Property(x => x.EvidenceFileId).HasColumnName("evidence_file_id");
        builder.Property(x => x.VerifiedBy).HasColumnName("verified_by");
        builder.Property(x => x.VerifiedAt).HasColumnName("verified_at");
        builder.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        builder.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(1000);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.SourceProductId, x.TargetProductId, x.EffectiveFrom }).IsUnique()
            .HasDatabaseName("ix_compatibility_rules_pair_effective");
        builder.HasIndex(x => new { x.SourceProductId, x.Status }).HasDatabaseName("ix_compatibility_rules_source_status");
        builder.HasIndex(x => new { x.TargetProductId, x.Status }).HasDatabaseName("ix_compatibility_rules_target_status");

        builder.ToTable(table => table.HasCheckConstraint(
            "ck_compatibility_rules_distinct",
            "source_product_id <> target_product_id"));

        // INV-18 at the storage level: a published rule always carries verified evidence.
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_compatibility_rules_published_evidence",
            "status <> 'Published' OR (verified_by IS NOT NULL AND verified_at IS NOT NULL"
            + " AND evidence_type IS NOT NULL AND length(btrim(evidence_reference)) > 0"
            + " AND (result <> 'Conditional' OR (condition_text_ar IS NOT NULL AND condition_text_en IS NOT NULL)))"));

        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.SourceProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.TargetProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.EvidenceFileId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.VerifiedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductCompatibilityConfiguration : IEntityTypeConfiguration<ProductCompatibility>
{
    public void Configure(EntityTypeBuilder<ProductCompatibility> builder)
    {
        builder.ToTable("product_compatibility");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ProductId).HasColumnName("product_id");
        builder.Property(x => x.CompatibleWithProductId).HasColumnName("compatible_with_product_id");
        builder.Property(x => x.Result).HasColumnName("result").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.CompatibilityRuleId).HasColumnName("compatibility_rule_id");
        builder.Property(x => x.EvidenceSummaryAr).HasColumnName("evidence_summary_ar").HasMaxLength(500);
        builder.Property(x => x.EvidenceSummaryEn).HasColumnName("evidence_summary_en").HasMaxLength(500);
        builder.Property(x => x.VerifiedAt).HasColumnName("verified_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.ProductId, x.CompatibleWithProductId }).IsUnique()
            .HasDatabaseName("ux_product_compatibility_pair");
        builder.HasIndex(x => new { x.ProductId, x.Result }).HasDatabaseName("ix_product_compatibility_product_result");

        builder.ToTable(table => table.HasCheckConstraint(
            "ck_product_compatibility_distinct",
            "product_id <> compatible_with_product_id"));

        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.CompatibleWithProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CompatibilityRule>().WithMany().HasForeignKey(x => x.CompatibilityRuleId).OnDelete(DeleteBehavior.Restrict);
    }
}
