using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class PaymentGroupConfiguration : IEntityTypeConfiguration<PaymentGroup>
{
    public void Configure(EntityTypeBuilder<PaymentGroup> builder)
    {
        builder.ToTable("payment_groups");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.GroupNumber).HasColumnName("group_number").HasMaxLength(32).IsRequired();
        builder.Property(x => x.OrderId).HasColumnName("order_id");
        builder.Property(x => x.Purpose).HasColumnName("purpose").HasMaxLength(20).HasDefaultValue("Order");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Provider).HasColumnName("provider").HasMaxLength(40);
        builder.Property(x => x.TotalAmount).HasColumnName("total_amount").HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.GroupNumber).IsUnique().HasDatabaseName("ux_payment_groups_number");
        builder.HasIndex(x => new { x.OrderId, x.Status }).HasDatabaseName("ix_payment_groups_order_status");
        // INV-40: at most one paid attempt per order.
        builder.HasIndex(x => x.OrderId).IsUnique().HasFilter("status = 'Paid'")
            .HasDatabaseName("ux_payment_groups_one_paid");

        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.PaymentGroupId).HasColumnName("payment_group_id");
        builder.Property(x => x.Method).HasColumnName("method").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Provider).HasColumnName("provider").HasMaxLength(40);
        builder.Property(x => x.ProviderReference).HasColumnName("provider_reference").HasMaxLength(120);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Amount).HasColumnName("amount").HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.PaidAt).HasColumnName("paid_at");
        builder.Property(x => x.FailedReason).HasColumnName("failed_reason").HasMaxLength(500);
        builder.Property(x => x.ReceivedById).HasColumnName("received_by_id");
        builder.Property(x => x.ProofFileId).HasColumnName("proof_file_id");
        builder.Property(x => x.IdempotencyRecordId).HasColumnName("idempotency_record_id");
        builder.Property(x => x.ProviderEventId).HasColumnName("provider_event_id").HasMaxLength(120);
        builder.Property(x => x.TransferReference).HasColumnName("transfer_reference").HasMaxLength(120);
        builder.Property(x => x.TransferDeclaredAmount).HasColumnName("transfer_declared_amount").HasPrecision(18, 2);
        builder.Property(x => x.TransferDate).HasColumnName("transfer_date");
        builder.Property(x => x.TransferSenderBank).HasColumnName("transfer_sender_bank").HasMaxLength(120);
        builder.Property(x => x.TransferSubmittedAt).HasColumnName("transfer_submitted_at");
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.PaymentGroupId, x.Status }).HasDatabaseName("ix_payments_group_status");
        builder.HasIndex(x => new { x.Status, x.CreatedAt }).HasDatabaseName("ix_payments_status_created");
        // INV-42: a provider reference is applied once, whatever a webhook replay sends.
        builder.HasIndex(x => new { x.Provider, x.ProviderReference })
            .IsUnique()
            .HasFilter("provider_reference IS NOT NULL")
            .HasDatabaseName("ux_payments_provider_reference");
        builder.HasIndex(x => x.ProviderEventId).IsUnique().HasFilter("provider_event_id IS NOT NULL")
            .HasDatabaseName("ux_payments_provider_event");
        builder.ToTable(table => table.HasCheckConstraint("ck_payments_amount", "amount > 0"));

        builder.HasOne<PaymentGroup>().WithMany().HasForeignKey(x => x.PaymentGroupId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ReceivedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.ProofFileId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IdempotencyRecord>().WithMany().HasForeignKey(x => x.IdempotencyRecordId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("idempotency_records");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Scope).HasColumnName("scope").HasMaxLength(64).IsRequired();
        builder.Property(x => x.KeyHash).HasColumnName("key_hash").HasMaxLength(128).IsRequired();
        builder.Property(x => x.RequestHash).HasColumnName("request_hash").HasMaxLength(128).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ResponseStatusCode).HasColumnName("response_status_code");
        builder.Property(x => x.ResponseBody).HasColumnName("response_body").HasColumnType("jsonb");
        builder.Property(x => x.ResourceType).HasColumnName("resource_type").HasMaxLength(80);
        builder.Property(x => x.ResourceId).HasColumnName("resource_id");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");

        builder.HasIndex(x => new { x.Scope, x.KeyHash }).IsUnique().HasDatabaseName("ux_idempotency_scope_key");
        builder.HasIndex(x => x.ExpiresAt).HasDatabaseName("ix_idempotency_expires");
    }
}