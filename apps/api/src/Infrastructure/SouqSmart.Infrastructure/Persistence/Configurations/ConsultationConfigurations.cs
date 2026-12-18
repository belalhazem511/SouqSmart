using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class ConsultationRequestConfiguration : IEntityTypeConfiguration<ConsultationRequest>
{
    public void Configure(EntityTypeBuilder<ConsultationRequest> builder)
    {
        builder.ToTable("consultation_requests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.RequestNumber).HasColumnName("request_number").HasMaxLength(32).IsRequired();
        builder.Property(x => x.CustomerUserId).HasColumnName("customer_user_id");
        builder.Property(x => x.BusinessProfileId).HasColumnName("business_profile_id");
        builder.Property(x => x.Topic).HasColumnName("topic").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasColumnType("text").IsRequired();
        builder.Property(x => x.PreferredDate).HasColumnName("preferred_date");
        builder.Property(x => x.ScheduledAt).HasColumnName("scheduled_at");
        builder.Property(x => x.AssignedToUserId).HasColumnName("assigned_to_user_id");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.MeetingReference).HasColumnName("meeting_reference").HasMaxLength(300);
        builder.Property(x => x.CompletedAt).HasColumnName("completed_at");
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(1000);
        builder.Property(x => x.Channel).HasColumnName("channel").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ContactName).HasColumnName("contact_name").HasMaxLength(200).IsRequired();
        builder.Property(x => x.ContactPhone).HasColumnName("contact_phone").HasMaxLength(32).IsRequired();
        builder.Property(x => x.PreferredSlots).HasColumnName("preferred_slots").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.AttachmentFileIds).HasColumnName("attachment_file_ids").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.VisibleNotesAr).HasColumnName("visible_notes_ar").HasMaxLength(1000);
        builder.Property(x => x.VisibleNotesEn).HasColumnName("visible_notes_en").HasMaxLength(1000);
        builder.Property(x => x.OutcomeSummaryAr).HasColumnName("outcome_summary_ar").HasMaxLength(2000);
        builder.Property(x => x.OutcomeSummaryEn).HasColumnName("outcome_summary_en").HasMaxLength(2000);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.RequestNumber).IsUnique().HasDatabaseName("ux_consultation_requests_number");
        builder.HasIndex(x => new { x.CustomerUserId, x.CreatedAt })
            .HasDatabaseName("ix_consultation_requests_customer_created");
        builder.HasIndex(x => new { x.AssignedToUserId, x.Status })
            .HasDatabaseName("ix_consultation_requests_assigned_status");
        builder.HasIndex(x => new { x.Status, x.ScheduledAt })
            .HasDatabaseName("ix_consultation_requests_status_scheduled");

        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<BusinessProfile>().WithMany().HasForeignKey(x => x.BusinessProfileId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.AssignedToUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
