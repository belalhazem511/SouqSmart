using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class FinancialTransactionConfiguration : IEntityTypeConfiguration<FinancialTransaction>
{
    public void Configure(EntityTypeBuilder<FinancialTransaction> builder)
    {
        builder.ToTable("financial_transactions");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.OrderId).HasColumnName("order_id");
        builder.Property(x => x.VendorOrderId).HasColumnName("vendor_order_id");
        builder.Property(x => x.PaymentId).HasColumnName("payment_id");
        builder.Property(x => x.RefundId).HasColumnName("refund_id");
        builder.Property(x => x.SettlementId).HasColumnName("settlement_id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.Amount).HasColumnName("amount").HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.Description).HasColumnName("description").HasMaxLength(500);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(x => new { x.VendorOrderId, x.CreatedAt }).HasDatabaseName("ix_financial_transactions_vendor_order");
        builder.HasIndex(x => x.SettlementId).HasDatabaseName("ix_financial_transactions_settlement");
        builder.HasIndex(x => new { x.Type, x.CreatedAt }).HasDatabaseName("ix_financial_transactions_type_created");
        builder.HasIndex(x => new { x.CompanyId, x.CreatedAt }).HasDatabaseName("ix_financial_transactions_company");
        // The ledger guard: one Sale row per vendor order per payment, whatever a replay tries.
        builder.HasIndex(x => new { x.PaymentId, x.VendorOrderId, x.Type })
            .IsUnique()
            .HasFilter("payment_id IS NOT NULL AND vendor_order_id IS NOT NULL")
            .HasDatabaseName("ux_financial_transactions_payment_vendor_type");

        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VendorOrder>().WithMany().HasForeignKey(x => x.VendorOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Refund>().WithMany().HasForeignKey(x => x.RefundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Settlement>().WithMany().HasForeignKey(x => x.SettlementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SettlementConfiguration : IEntityTypeConfiguration<Settlement>
{
    public void Configure(EntityTypeBuilder<Settlement> builder)
    {
        builder.ToTable("settlements");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.SettlementNumber).HasColumnName("settlement_number").HasMaxLength(32).IsRequired();
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.PeriodStart).HasColumnName("period_start");
        builder.Property(x => x.PeriodEnd).HasColumnName("period_end");
        builder.Property(x => x.GrossSales).HasColumnName("gross_sales").HasPrecision(18, 2);
        builder.Property(x => x.CommissionTotal).HasColumnName("commission_total").HasPrecision(18, 2);
        builder.Property(x => x.RefundTotal).HasColumnName("refund_total").HasPrecision(18, 2);
        builder.Property(x => x.AdjustmentTotal).HasColumnName("adjustment_total").HasPrecision(18, 2);
        builder.Property(x => x.NetPayable).HasColumnName("net_payable").HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ApprovedBy).HasColumnName("approved_by");
        builder.Property(x => x.ApprovedAt).HasColumnName("approved_at");
        builder.Property(x => x.PaidAt).HasColumnName("paid_at");
        builder.Property(x => x.PaymentReference).HasColumnName("payment_reference").HasMaxLength(120);
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.SettlementNumber).IsUnique().HasDatabaseName("ux_settlements_number");
        builder.HasIndex(x => x.PaymentReference).IsUnique().HasFilter("payment_reference IS NOT NULL")
            .HasDatabaseName("ux_settlements_payment_reference");
        builder.HasIndex(x => new { x.CompanyId, x.PeriodStart, x.PeriodEnd }).IsUnique()
            .HasDatabaseName("ux_settlements_company_period");
        builder.HasIndex(x => new { x.CompanyId, x.Status }).HasDatabaseName("ix_settlements_company_status");

        builder.ToTable(table => table.HasCheckConstraint(
            "ck_settlements_period",
            "period_end >= period_start AND commission_total >= 0 AND refund_total >= 0"));

        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ApprovedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("refunds");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.RefundNumber).HasColumnName("refund_number").HasMaxLength(32).IsRequired();
        builder.Property(x => x.PaymentId).HasColumnName("payment_id");
        builder.Property(x => x.OrderId).HasColumnName("order_id");
        builder.Property(x => x.VendorOrderId).HasColumnName("vendor_order_id");
        builder.Property(x => x.Amount).HasColumnName("amount").HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.RequestedBy).HasColumnName("requested_by");
        builder.Property(x => x.ProcessedBy).HasColumnName("processed_by");
        builder.Property(x => x.ProcessedAt).HasColumnName("processed_at");
        builder.Property(x => x.ProviderReference).HasColumnName("provider_reference").HasMaxLength(120);
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.RefundNumber).IsUnique().HasDatabaseName("ux_refunds_number");
        builder.HasIndex(x => x.ProviderReference).IsUnique().HasFilter("provider_reference IS NOT NULL")
            .HasDatabaseName("ux_refunds_provider_reference");
        builder.HasIndex(x => x.PaymentId).HasDatabaseName("ix_refunds_payment");
        builder.HasIndex(x => x.OrderId).HasDatabaseName("ix_refunds_order");
        builder.HasIndex(x => x.Status).HasDatabaseName("ix_refunds_status");

        builder.ToTable(table => table.HasCheckConstraint("ck_refunds_amount", "amount > 0"));

        builder.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VendorOrder>().WithMany().HasForeignKey(x => x.VendorOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.RequestedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ProcessedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoices");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.InvoiceNumber).HasColumnName("invoice_number").HasMaxLength(32).IsRequired();
        builder.Property(x => x.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.OrderId).HasColumnName("order_id");
        builder.Property(x => x.VendorOrderId).HasColumnName("vendor_order_id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.IssuedToUserId).HasColumnName("issued_to_user_id");
        builder.Property(x => x.Subtotal).HasColumnName("subtotal").HasPrecision(18, 2);
        builder.Property(x => x.TaxTotal).HasColumnName("tax_total").HasPrecision(18, 2);
        builder.Property(x => x.Total).HasColumnName("total").HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("EGP");
        builder.Property(x => x.PdfFileId).HasColumnName("pdf_file_id");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.IssuedAt).HasColumnName("issued_at");
        builder.Property(x => x.VoidReason).HasColumnName("void_reason").HasMaxLength(300);
        builder.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.InvoiceNumber).IsUnique().HasDatabaseName("ux_invoices_number");
        builder.HasIndex(x => x.OrderId).HasDatabaseName("ix_invoices_order");
        builder.HasIndex(x => new { x.CompanyId, x.Type, x.IssuedAt }).HasDatabaseName("ix_invoices_company_type");

        builder.ToTable(table => table.HasCheckConstraint(
            "ck_invoices_party",
            "order_id IS NOT NULL OR company_id IS NOT NULL OR issued_to_user_id IS NOT NULL"));

        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VendorOrder>().WithMany().HasForeignKey(x => x.VendorOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.IssuedToUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.PdfFileId).OnDelete(DeleteBehavior.Restrict);
    }
}
