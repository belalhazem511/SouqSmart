namespace SouqSmart.Domain.Enums;

/// <summary>Refund lifecycle from `01-status-machines.md` §4. Entity-only in S8 (no refund route).</summary>
public enum RefundStatus
{
    Requested,
    Approved,
    Processing,
    Completed,
    Rejected,
    Failed,
    Cancelled,
}

/// <summary>Settlement lifecycle from `01-status-machines.md` §5.</summary>
public enum SettlementStatus
{
    Draft,
    PendingApproval,
    Approved,
    Processing,
    Paid,
    Failed,
    Cancelled,
}

/// <summary>Invoices are never deleted (INV-48): a wrong one is voided and a new one issued.</summary>
public enum InvoiceStatus
{
    Draft,
    Issued,
    Void,
}

/// <summary>Append-only vendor ledger entry types (INV-45).</summary>
public enum FinancialTransactionType
{
    Sale,
    Commission,
    Refund,
    Payout,
    Adjustment,
    Fee,
}
