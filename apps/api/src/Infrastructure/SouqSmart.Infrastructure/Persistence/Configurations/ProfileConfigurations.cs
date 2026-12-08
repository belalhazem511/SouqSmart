using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class CustomerProfileConfiguration : IEntityTypeConfiguration<CustomerProfile>
{
    public void Configure(EntityTypeBuilder<CustomerProfile> builder)
    {
        builder.ToTable("customer_profiles");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.FullNameAr).HasColumnName("full_name_ar").HasMaxLength(200).IsRequired();
        builder.Property(x => x.FullNameEn).HasColumnName("full_name_en").HasMaxLength(200);
        builder.Property(x => x.BirthDate).HasColumnName("birth_date");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.UserId).IsUnique().HasDatabaseName("ix_customer_profiles_user_id");

        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class BusinessProfileConfiguration : IEntityTypeConfiguration<BusinessProfile>
{
    public void Configure(EntityTypeBuilder<BusinessProfile> builder)
    {
        builder.ToTable("business_profiles");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CustomerProfileId).HasColumnName("customer_profile_id");
        builder.Property(x => x.LegalNameAr).HasColumnName("legal_name_ar").HasMaxLength(200).IsRequired();
        builder.Property(x => x.LegalNameEn).HasColumnName("legal_name_en").HasMaxLength(200).IsRequired();
        builder.Property(x => x.TaxRegistrationNumber).HasColumnName("tax_registration_number").HasMaxLength(50);
        builder.Property(x => x.CommercialRegisterNumber).HasColumnName("commercial_register_number").HasMaxLength(50);
        builder.Property(x => x.Industry).HasColumnName("industry").HasMaxLength(100);
        builder.Property(x => x.VerificationStatus).HasColumnName("verification_status").HasMaxLength(20).IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.CustomerProfileId).IsUnique().HasDatabaseName("ix_business_profiles_customer_profile_id");
        builder.HasIndex(x => x.TaxRegistrationNumber).IsUnique()
            .HasDatabaseName("ix_business_profiles_tax_number")
            .HasFilter("tax_registration_number IS NOT NULL");

        builder.HasOne<CustomerProfile>().WithMany().HasForeignKey(x => x.CustomerProfileId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AddressConfiguration : IEntityTypeConfiguration<Address>
{
    public void Configure(EntityTypeBuilder<Address> builder)
    {
        builder.ToTable("addresses");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.CustomerProfileId).HasColumnName("customer_profile_id");
        builder.Property(x => x.Label).HasColumnName("label").HasMaxLength(50).IsRequired();
        builder.Property(x => x.RecipientName).HasColumnName("recipient_name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(32).IsRequired();
        builder.Property(x => x.CountryCode).HasColumnName("country_code").HasMaxLength(2).IsRequired().HasDefaultValue("EG");
        builder.Property(x => x.Governorate).HasColumnName("governorate").HasMaxLength(100).IsRequired();
        builder.Property(x => x.City).HasColumnName("city").HasMaxLength(100).IsRequired();
        builder.Property(x => x.District).HasColumnName("district").HasMaxLength(100);
        builder.Property(x => x.StreetLine1).HasColumnName("street_line_1").HasMaxLength(300).IsRequired();
        builder.Property(x => x.StreetLine2).HasColumnName("street_line_2").HasMaxLength(300);
        builder.Property(x => x.BuildingNumber).HasColumnName("building_number").HasMaxLength(20);
        builder.Property(x => x.Floor).HasColumnName("floor").HasMaxLength(20);
        builder.Property(x => x.Apartment).HasColumnName("apartment").HasMaxLength(20);
        builder.Property(x => x.PostalCode).HasColumnName("postal_code").HasMaxLength(20);
        builder.Property(x => x.IsDefaultShipping).HasColumnName("is_default_shipping").HasDefaultValue(false);
        builder.Property(x => x.IsDefaultBilling).HasColumnName("is_default_billing").HasDefaultValue(false);
        builder.Property(x => x.ArchivedAt).HasColumnName("archived_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.CustomerProfileId).HasDatabaseName("ix_addresses_customer_profile_id");
        builder.HasIndex(x => x.Governorate).HasDatabaseName("ix_addresses_governorate");

        // One default shipping address per owner (Phase 1 constraint).
        builder.HasIndex(x => x.CustomerProfileId).IsUnique()
            .HasDatabaseName("ux_addresses_default_shipping")
            .HasFilter("is_default_shipping AND archived_at IS NULL");

        builder.HasOne<CustomerProfile>().WithMany().HasForeignKey(x => x.CustomerProfileId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
