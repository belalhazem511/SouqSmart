using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// Append-only vendor ledger (INV-45). A correction is a new signed row, never an edit or a delete.
/// </summary>
public sealed class FinancialTransaction : AuditableEntity
{
    private FinancialTransaction() { }

    public FinancialTransactionType Type { get; private set; }
    public Guid? OrderId { get; private set; }
    public Guid? VendorOrderId { get; private set; }
    public Guid? PaymentId { get; private set; }
    public Guid? RefundId { get; private set; }
    public Guid? SettlementId { get; private set; }
    public Guid? CompanyId { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = "EGP";
    public string? Description { get; private set; }

    public static FinancialTransaction Record(
        FinancialTransactionType type,
        decimal amount,
        string currency,
        DateTimeOffset now,
        Guid? companyId = null,
        Guid? orderId = null,
        Guid? vendorOrderId = null,
        Guid? paymentId = null,
        Guid? refundId = null,
        Guid? settlementId = null,
        string? description = null)
    {
        if (amount == 0m) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (companyId is null && orderId is null && vendorOrderId is null
            && paymentId is null && refundId is null && settlementId is null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new FinancialTransaction
        {
            Type = type,
            Amount = amount,
            Currency = currency,
            CompanyId = companyId,
            OrderId = orderId,
            VendorOrderId = vendorOrderId,
            PaymentId = paymentId,
            RefundId = refundId,
            SettlementId = settlementId,
            Description = description,
            CreatedAt = now,
        };
    }
}

/// <summary>A vendor payout period. `NetPayable = Gross − Commission − Refund + Adjustment` (INV-46).</summary>
public sealed class Settlement : AuditableEntity
{
    private Settlement() { }

    public string SettlementNumber { get; private set; } = string.Empty;
    public Guid CompanyId { get; private set; }
    public DateOnly PeriodStart { get; private set; }
    public DateOnly PeriodEnd { get; private set; }
    public decimal GrossSales { get; private set; }
    public decimal CommissionTotal { get; private set; }
    public decimal RefundTotal { get; private set; }
    public decimal AdjustmentTotal { get; private set; }
    public decimal NetPayable { get; private set; }
    public string Currency { get; private set; } = "EGP";
    public SettlementStatus Status { get; private set; } = SettlementStatus.Draft;
    public Guid? ApprovedBy { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }
    public string? PaymentReference { get; private set; }
    public uint Version { get; private set; }

    public static Settlement Draft(
        string settlementNumber,
        Guid companyId,
        DateOnly periodStart,
        DateOnly periodEnd,
        decimal grossSales,
        decimal commissionTotal,
        decimal refundTotal,
        decimal adjustmentTotal,
        string currency,
        DateTimeOffset now)
    {
        if (periodEnd < periodStart) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (commissionTotal < 0m || refundTotal < 0m) throw new BusinessRuleException(ErrorCodes.ValidationError);

        return new Settlement
        {
            SettlementNumber = settlementNumber,
            CompanyId = companyId,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            GrossSales = grossSales,
            CommissionTotal = commissionTotal,
            RefundTotal = refundTotal,
            AdjustmentTotal = adjustmentTotal,
            NetPayable = grossSales - commissionTotal - refundTotal + adjustmentTotal,
            Currency = currency,
            CreatedAt = now,
        };
    }

    public void Submit(DateTimeOffset now)
    {
        if (Status != SettlementStatus.Draft) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = SettlementStatus.PendingApproval;
        MarkUpdated(now);
    }

    public void Approve(Guid approvedBy, DateTimeOffset now)
    {
        if (Status != SettlementStatus.PendingApproval) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = SettlementStatus.Approved;
        ApprovedBy = approvedBy;
        ApprovedAt = now;
        MarkUpdated(now);
    }

    public void ConfirmPaid(string paymentReference, DateTimeOffset now)
    {
        if (Status is not (SettlementStatus.Approved or SettlementStatus.Processing))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (string.IsNullOrWhiteSpace(paymentReference)) throw new BusinessRuleException(ErrorCodes.ValidationError);
        Status = SettlementStatus.Paid;
        PaymentReference = paymentReference;
        PaidAt = now;
        MarkUpdated(now);
    }
}

/// <summary>
/// A refund in the S8 scope exists as a record only: no refund route is served, so nothing creates one
/// beyond seeding or a later slice. The cap is still part of the entity (INV-44).
/// </summary>
public sealed class Refund : AuditableEntity
{
    private Refund() { }

    public string RefundNumber { get; private set; } = string.Empty;
    public Guid PaymentId { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid? VendorOrderId { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = "EGP";
    public string Reason { get; private set; } = string.Empty;
    public RefundStatus Status { get; private set; } = RefundStatus.Requested;
    public Guid? RequestedBy { get; private set; }
    public Guid? ProcessedBy { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public string? ProviderReference { get; private set; }
    public uint Version { get; private set; }

    public static Refund Request(
        string refundNumber,
        Guid paymentId,
        Guid orderId,
        decimal amount,
        decimal captured,
        decimal alreadyRefunded,
        string currency,
        string reason,
        Guid? requestedBy,
        DateTimeOffset now)
    {
        if (amount <= 0m) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (amount > captured - alreadyRefunded)
        {
            throw new BusinessRuleException(ErrorCodes.RefundExceedsCaptured);
        }

        return new Refund
        {
            RefundNumber = refundNumber,
            PaymentId = paymentId,
            OrderId = orderId,
            Amount = amount,
            Currency = currency,
            Reason = reason,
            RequestedBy = requestedBy,
            CreatedAt = now,
        };
    }
}

/// <summary>Issued invoices are immutable except for the Void transition (INV-48).</summary>
public sealed class Invoice : AuditableEntity
{
    private Invoice() { }

    public string InvoiceNumber { get; private set; } = string.Empty;
    public InvoiceType Type { get; private set; } = InvoiceType.Sale;
    public Guid? OrderId { get; private set; }
    public Guid? VendorOrderId { get; private set; }
    public Guid? CompanyId { get; private set; }
    public Guid? IssuedToUserId { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal TaxTotal { get; private set; }
    public decimal Total { get; private set; }
    public string Currency { get; private set; } = "EGP";
    public Guid? PdfFileId { get; private set; }
    public InvoiceStatus Status { get; private set; } = InvoiceStatus.Draft;
    public DateTimeOffset? IssuedAt { get; private set; }
    public string? VoidReason { get; private set; }
    public uint Version { get; private set; }

    public static Invoice IssueSale(
        string invoiceNumber,
        Guid orderId,
        Guid issuedToUserId,
        decimal subtotal,
        decimal taxTotal,
        decimal total,
        string currency,
        DateTimeOffset now) =>
        new()
        {
            InvoiceNumber = invoiceNumber,
            Type = InvoiceType.Sale,
            OrderId = orderId,
            IssuedToUserId = issuedToUserId,
            Subtotal = subtotal,
            TaxTotal = taxTotal,
            Total = total,
            Currency = currency,
            Status = InvoiceStatus.Issued,
            IssuedAt = now,
            CreatedAt = now,
        };

    public void Void(string reason, DateTimeOffset now)
    {
        if (Status == InvoiceStatus.Void) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessRuleException(ErrorCodes.ValidationError);
        Status = InvoiceStatus.Void;
        VoidReason = reason;
        MarkUpdated(now);
    }
}
