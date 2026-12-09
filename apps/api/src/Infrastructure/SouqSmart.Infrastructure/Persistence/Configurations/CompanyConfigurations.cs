using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class CompanyTypeConfiguration : IEntityTypeConfiguration<CompanyType>
{
    public void Configure(EntityTypeBuilder<CompanyType> builder)
    {
        builder.ToTable("company_types");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
        builder.Property(x => x.NameAr).HasColumnName("name_ar").HasMaxLength(100).IsRequired();
        builder.Property(x => x.NameEn).HasColumnName("name_en").HasMaxLength(100).IsRequired();
        builder.Property(x => x.DescriptionAr).HasColumnName("description_ar").HasMaxLength(300);
        builder.Property(x => x.DescriptionEn).HasColumnName("description_en").HasMaxLength(300);
        builder.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        builder.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("ix_company_types_code");

        builder.HasData(CompanyTypesSeed.Rows.Select(row => new CompanyTypeSeedData
        {
            Id = row.Id,
            Code = row.Code,
            NameAr = row.NameAr,
            NameEn = row.NameEn,
            SortOrder = row.SortOrder,
        }));
    }
}

/// <summary>Shape used only by the migration seed.</summary>
internal sealed class CompanyTypeSeedData
{
    public Guid Id { get; init; }

    public string Code { get; init; } = null!;

    public string NameAr { get; init; } = null!;

    public string NameEn { get; init; } = null!;

    public string? DescriptionAr { get; init; }

    public string? DescriptionEn { get; init; }

    public bool IsActive { get; init; } = true;

    public int SortOrder { get; init; }
}

public sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ToTable("companies");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(160).IsRequired();
        builder.Property(x => x.LegalNameAr).HasColumnName("legal_name_ar").HasMaxLength(200).IsRequired();
        builder.Property(x => x.LegalNameEn).HasColumnName("legal_name_en").HasMaxLength(200).IsRequired();
        builder.Property(x => x.DisplayNameAr).HasColumnName("display_name_ar").HasMaxLength(200).IsRequired();
        builder.Property(x => x.DisplayNameEn).HasColumnName("display_name_en").HasMaxLength(200).IsRequired();
        builder.Property(x => x.DescriptionAr).HasColumnName("description_ar");
        builder.Property(x => x.DescriptionEn).HasColumnName("description_en");
        builder.Property(x => x.CompanyTypeId).HasColumnName("company_type_id");
        builder.Property(x => x.LogoFileId).HasColumnName("logo_file_id");
        builder.Property(x => x.CoverFileId).HasColumnName("cover_file_id");
        builder.Property(x => x.Email).HasColumnName("email").HasMaxLength(320).IsRequired();
        builder.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(32).IsRequired();
        builder.Property(x => x.Website).HasColumnName("website").HasMaxLength(300);
        builder.Property(x => x.TaxRegistrationNumber).HasColumnName("tax_registration_number").HasMaxLength(50);
        builder.Property(x => x.CommercialRegisterNumber).HasColumnName("commercial_register_number").HasMaxLength(50);
        builder.Property(x => x.AddressGovernorate).HasColumnName("address_governorate").HasMaxLength(100);
        builder.Property(x => x.AddressCity).HasColumnName("address_city").HasMaxLength(100);
        builder.Property(x => x.AddressLine1).HasColumnName("address_line_1").HasMaxLength(300);
        builder.Property(x => x.WorkingHours).HasColumnName("working_hours").HasMaxLength(500);
        builder.Property(x => x.YearFounded).HasColumnName("year_founded");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.IsVerified).HasColumnName("is_verified").HasDefaultValue(false);
        builder.Property(x => x.SellingPaused).HasColumnName("selling_paused").HasDefaultValue(false);
        builder.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
        builder.Property(x => x.ApprovedAt).HasColumnName("approved_at");
        builder.Property(x => x.ReviewedAt).HasColumnName("reviewed_at");
        builder.Property(x => x.ReviewedBy).HasColumnName("reviewed_by");
        builder.Property(x => x.RejectionReasonCode).HasColumnName("rejection_reason_code").HasConversion<string>().HasMaxLength(40);
        builder.Property(x => x.RejectionReasonAr).HasColumnName("rejection_reason_ar").HasMaxLength(500);
        builder.Property(x => x.RejectionReasonEn).HasColumnName("rejection_reason_en").HasMaxLength(500);
        builder.Property(x => x.RatingAverage).HasColumnName("rating_average").HasColumnType("numeric(3,2)").HasDefaultValue(0m);
        builder.Property(x => x.RatingCount).HasColumnName("rating_count").HasDefaultValue(0);
        builder.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.Ignore(x => x.IsPubliclyVisible);
        builder.Ignore(x => x.CanSell);

        builder.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("ix_companies_slug");
        builder.HasIndex(x => x.TaxRegistrationNumber).IsUnique()
            .HasDatabaseName("ix_companies_tax_number")
            .HasFilter("tax_registration_number IS NOT NULL");
        builder.HasIndex(x => x.CommercialRegisterNumber).IsUnique()
            .HasDatabaseName("ix_companies_commercial_register")
            .HasFilter("commercial_register_number IS NOT NULL");
        builder.HasIndex(x => x.Status).HasDatabaseName("ix_companies_status");
        builder.HasIndex(x => x.CompanyTypeId).HasDatabaseName("ix_companies_company_type_id");
        builder.HasIndex(x => x.IsVerified).HasDatabaseName("ix_companies_is_verified");

        builder.HasOne(x => x.CompanyType).WithMany().HasForeignKey(x => x.CompanyTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.LogoFileId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.CoverFileId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CompanyMembershipConfiguration : IEntityTypeConfiguration<CompanyMembership>
{
    public void Configure(EntityTypeBuilder<CompanyMembership> builder)
    {
        builder.ToTable("company_memberships");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.UserAccountId).HasColumnName("user_account_id");
        builder.Property(x => x.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.InvitedBy).HasColumnName("invited_by");
        builder.Property(x => x.InvitedAt).HasColumnName("invited_at");
        builder.Property(x => x.JoinedAt).HasColumnName("joined_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.Ignore(x => x.IsActive);
        builder.Ignore(x => x.CanWriteProfile);
        builder.Ignore(x => x.IsOwner);

        builder.HasIndex(x => new { x.CompanyId, x.UserAccountId }).IsUnique()
            .HasDatabaseName("ix_company_memberships_company_user");
        builder.HasIndex(x => new { x.UserAccountId, x.Status }).HasDatabaseName("ix_company_memberships_user_status");

        // At most one active Owner per company (INV-04).
        builder.HasIndex(x => x.CompanyId).IsUnique()
            .HasDatabaseName("ux_company_memberships_active_owner")
            .HasFilter("role = 'Owner' AND status = 'Active'");

        builder.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.InvitedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CompanyDocumentConfiguration : IEntityTypeConfiguration<CompanyDocument>
{
    public void Configure(EntityTypeBuilder<CompanyDocument> builder)
    {
        builder.ToTable("company_documents");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.FileAssetId).HasColumnName("file_asset_id");
        builder.Property(x => x.DocumentType).HasColumnName("document_type").HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.IssuedAt).HasColumnName("issued_at");
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.Property(x => x.ReviewedBy).HasColumnName("reviewed_by");
        builder.Property(x => x.ReviewedAt).HasColumnName("reviewed_at");
        builder.Property(x => x.RejectionReason).HasColumnName("rejection_reason").HasMaxLength(500);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.Ignore(x => x.IsUsable);

        builder.HasIndex(x => new { x.CompanyId, x.DocumentType }).HasDatabaseName("ix_company_documents_company_type");
        builder.HasIndex(x => new { x.CompanyId, x.DocumentType, x.FileAssetId }).IsUnique()
            .HasDatabaseName("ix_company_documents_unique_file");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.FileAssetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CompanyBadgeConfiguration : IEntityTypeConfiguration<CompanyBadge>
{
    public void Configure(EntityTypeBuilder<CompanyBadge> builder)
    {
        builder.ToTable("company_badges");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.BadgeType).HasColumnName("badge_type").HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(x => x.AwardedAt).HasColumnName("awarded_at");
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.Property(x => x.AwardedBy).HasColumnName("awarded_by");
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(300);

        builder.HasIndex(x => new { x.CompanyId, x.ExpiresAt }).HasDatabaseName("ix_company_badges_company_expires");
        builder.HasIndex(x => new { x.CompanyId, x.BadgeType, x.AwardedAt }).IsUnique()
            .HasDatabaseName("ix_company_badges_unique");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.AwardedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ServiceAreaConfiguration : IEntityTypeConfiguration<ServiceArea>
{
    public void Configure(EntityTypeBuilder<ServiceArea> builder)
    {
        builder.ToTable("service_areas");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.ServiceKind).HasColumnName("service_kind").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.CountryCode).HasColumnName("country_code").HasMaxLength(2).IsRequired().HasDefaultValue("EG");
        builder.Property(x => x.Governorate).HasColumnName("governorate").HasMaxLength(100).IsRequired();
        builder.Property(x => x.City).HasColumnName("city").HasMaxLength(100).IsRequired().HasDefaultValue(string.Empty);
        builder.Property(x => x.District).HasColumnName("district").HasMaxLength(100).IsRequired().HasDefaultValue(string.Empty);
        builder.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.CompanyId, x.ServiceKind, x.Governorate, x.City, x.District })
            .IsUnique()
            .HasDatabaseName("ix_service_areas_unique");
        builder.HasIndex(x => new { x.Governorate, x.ServiceKind }).HasDatabaseName("ix_service_areas_governorate");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CompanyApprovalReviewConfiguration : IEntityTypeConfiguration<CompanyApprovalReview>
{
    public void Configure(EntityTypeBuilder<CompanyApprovalReview> builder)
    {
        builder.ToTable("company_approval_reviews");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.Revision).HasColumnName("revision");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ReviewerId).HasColumnName("reviewer_id");
        builder.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
        builder.Property(x => x.DecidedAt).HasColumnName("decided_at");
        builder.Property(x => x.NoteAr).HasColumnName("note_ar");
        builder.Property(x => x.NoteEn).HasColumnName("note_en");
        builder.Property(x => x.ReasonCode).HasColumnName("reason_code").HasConversion<string>().HasMaxLength(40);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.CompanyId, x.Revision }).IsUnique()
            .HasDatabaseName("ix_company_approval_reviews_company_revision");
        builder.HasIndex(x => x.Status).HasDatabaseName("ix_company_approval_reviews_status");

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ReviewerId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Seeded reference data for company types. Fixed ids keep the migration deterministic.</summary>
public static class CompanyTypesSeed
{
    public static readonly IReadOnlyList<(Guid Id, string Code, string NameAr, string NameEn, int SortOrder)> Rows =
    [
        (Guid.Parse("0192f000-0000-7000-8000-0000000000a1"), "Vendor", "بائع", "Vendor", 1),
        (Guid.Parse("0192f000-0000-7000-8000-0000000000a2"), "Installer", "فني تركيب", "Installer", 2),
        (Guid.Parse("0192f000-0000-7000-8000-0000000000a3"), "Distributor", "موزع", "Distributor", 3),
        (Guid.Parse("0192f000-0000-7000-8000-0000000000a4"), "ServiceProvider", "مزود خدمة", "Service provider", 4),
    ];
}
