using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>
/// The persistence port for S8: payments, the append-only ledger, settlements and invoices. Every
/// write that moves money runs inside <see cref="BeginTransactionAsync"/> and uses the conditional
/// transitions here, so a second concurrent writer matches no row instead of double-applying.
/// </summary>
public interface IFinanceStore
{
    Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<Payment?> FindPaymentAsync(Guid id, CancellationToken cancellationToken);
    Task<Payment?> FindPaymentSnapshotAsync(Guid id, CancellationToken cancellationToken);
    Task<Payment?> FindOwnedPaymentAsync(Guid customerUserId, Guid id, CancellationToken cancellationToken);
    Task<Payment?> FindPaymentOfCompanyAsync(Guid companyId, Guid id, CancellationToken cancellationToken);
    Task<Payment?> FindPendingPaymentAsync(Guid paymentGroupId, CancellationToken cancellationToken);
    Task<Payment?> FindPaymentByProviderReferenceAsync(string provider, string reference, CancellationToken cancellationToken);
    Task<IReadOnlyList<Payment>> ListPaymentsForGroupAsync(Guid paymentGroupId, CancellationToken cancellationToken);
    Task<PaymentGroup?> FindPaymentGroupAsync(Guid id, CancellationToken cancellationToken);
    Task<PaymentGroup?> FindPaymentGroupForOrderAsync(Guid orderId, CancellationToken cancellationToken);
    Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken);

    /// <summary>Serializes callers that share one idempotency key (same pattern as checkout).</summary>
    Task AcquireIdempotencyLockAsync(string scope, string keyHash, CancellationToken cancellationToken);
    Task<IdempotencyRecord?> FindIdempotencyAsync(string scope, string keyHash, CancellationToken cancellationToken);
    Task AddIdempotencyAsync(IdempotencyRecord record, CancellationToken cancellationToken);

    /// <summary>
    /// `Pending|Authorized → Paid` as one statement. False means another writer already moved the row,
    /// so the caller must not write a second ledger row, invoice or status transition.
    /// </summary>
    Task<bool> TryMarkPaymentPaidAsync(
        Guid paymentId,
        Guid? receivedBy,
        string? providerReference,
        string? providerEventId,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<bool> TryMarkPaymentFailedAsync(Guid paymentId, string? reason, DateTimeOffset now, CancellationToken cancellationToken);

    Task<bool> TryMarkPaymentGroupPaidAsync(Guid paymentGroupId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Locks the payment row for the duration of the transaction (refund cap checks, INV-44).</summary>
    Task LockPaymentAsync(Guid paymentId, CancellationToken cancellationToken);

    /// <summary>Binds a payment to the provider that reported it, without loading the tracked row.</summary>
    Task BindProviderAsync(Guid paymentId, string provider, string? providerEventId, CancellationToken cancellationToken);

    Task AddLedgerAsync(FinancialTransaction transaction, CancellationToken cancellationToken);
    Task<bool> HasSaleLedgerAsync(Guid paymentId, Guid vendorOrderId, CancellationToken cancellationToken);
    Task<decimal> SumRefundedAsync(Guid paymentId, CancellationToken cancellationToken);

    Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken);
    Task<Invoice?> FindSaleInvoiceAsync(Guid orderId, CancellationToken cancellationToken);
    Task<(IReadOnlyList<Invoice> Items, int TotalCount)> ListInvoicesAsync(
        Guid orderId, int pageIndex, int pageSize, CancellationToken cancellationToken);

    Task AddSettlementAsync(Settlement settlement, CancellationToken cancellationToken);
    Task<Settlement?> FindSettlementForPeriodAsync(Guid companyId, DateOnly from, DateOnly to, CancellationToken cancellationToken);
    Task<(IReadOnlyList<Settlement> Items, int TotalCount)> ListSettlementsAsync(
        Guid? companyId,
        string? status,
        DateOnly? from,
        DateOnly? to,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<FinancialTransaction> Items, int TotalCount)> ListLedgerAsync(
        Guid companyId,
        string? type,
        DateTimeOffset? from,
        DateTimeOffset? to,
        Guid? orderId,
        Guid? settlementId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary>Period totals for a settlement draft: sale, commission and refund sums per company.</summary>
    Task<(decimal Sales, decimal Commission, decimal Refunds, decimal Adjustments)> SumLedgerForPeriodAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    Task<(IReadOnlyList<PaymentAdminRow> Items, int TotalCount)> ListAllPaymentsAsync(
        string? status,
        string? method,
        Guid? orderId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);

    Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken);
    Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken);

    /// <summary>Deletes one batch of expired idempotency rows and returns how many went (retention 24h).</summary>
    Task<int> DeleteExpiredIdempotencyBatchAsync(DateTimeOffset cutoff, int batchSize, CancellationToken cancellationToken);
}

/// <summary>The admin payment list row; it joins the order number so an operator needs no second call.</summary>
public sealed record PaymentAdminRow(
    Guid Id,
    Guid PaymentGroupId,
    Guid? OrderId,
    string? OrderNumber,
    string Status,
    string Method,
    decimal Amount,
    string Currency,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PaidAt,
    string? ProviderReference,
    string? TransferReference,
    Guid? ReceivedById);
