using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S7;

namespace SouqSmart.Tests.S8;

/// <summary>
/// The HTTP test double for the finance port. It shares the order store's payment, group and
/// idempotency lists so checkout-created rows are visible to the finance handlers, and it applies the
/// real domain transitions (never a bare status assignment), so the in-memory path enforces the same
/// state machine as PostgreSQL.
/// </summary>
public sealed class InMemoryFinanceStore(InMemoryOrderStore orders) : IFinanceStore
{
    public List<FinancialTransaction> Ledger { get; } = [];
    public List<Invoice> Invoices { get; } = [];
    public List<Settlement> Settlements { get; } = [];
    public List<AuditLog> Audits { get; } = [];
    public List<Refund> Refunds { get; } = [];

    public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken) =>
        Task.FromResult<ITransactionScope>(new NoopScope());

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<Payment?> FindPaymentAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(orders.Payments.FirstOrDefault(row => row.Id == id));

    public Task<Payment?> FindPaymentSnapshotAsync(Guid id, CancellationToken cancellationToken) =>
        FindPaymentAsync(id, cancellationToken);

    public async Task<Payment?> FindOwnedPaymentAsync(
        Guid customerUserId, Guid id, CancellationToken cancellationToken)
    {
        var payment = await FindPaymentAsync(id, cancellationToken);
        if (payment is null) return null;

        var paymentGroup = await FindPaymentGroupAsync(payment.PaymentGroupId, cancellationToken);
        if (paymentGroup?.OrderId is not { } orderId) return null;

        var order = await orders.FindByIdAsync(orderId, cancellationToken);
        return order?.CustomerUserId == customerUserId ? payment : null;
    }

    public async Task<Payment?> FindPaymentOfCompanyAsync(
        Guid companyId, Guid id, CancellationToken cancellationToken)
    {
        var payment = await FindPaymentAsync(id, cancellationToken);
        if (payment is null) return null;

        var paymentGroup = await FindPaymentGroupAsync(payment.PaymentGroupId, cancellationToken);
        if (paymentGroup?.OrderId is not { } orderId) return null;

        var vendorOrders = await orders.ListVendorOrdersByOrderAsync(orderId, cancellationToken);
        return vendorOrders.Any(row => row.CompanyId == companyId) ? payment : null;
    }

    public Task<Payment?> FindPendingPaymentAsync(Guid paymentGroupId, CancellationToken cancellationToken) =>
        Task.FromResult(orders.Payments.FirstOrDefault(row =>
            row.PaymentGroupId == paymentGroupId && row.Status == PaymentStatus.Pending));

    public Task<Payment?> FindPaymentByProviderReferenceAsync(
        string provider, string reference, CancellationToken cancellationToken) =>
        Task.FromResult(orders.Payments.FirstOrDefault(row =>
            row.Provider == provider && row.ProviderReference == reference));

    public Task<IReadOnlyList<Payment>> ListPaymentsForGroupAsync(
        Guid paymentGroupId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Payment>>(
            orders.Payments.Where(row => row.PaymentGroupId == paymentGroupId).ToArray());

    public Task<PaymentGroup?> FindPaymentGroupAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(orders.PaymentGroups.FirstOrDefault(row => row.Id == id));

    public Task<PaymentGroup?> FindPaymentGroupForOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
        Task.FromResult(orders.PaymentGroups
            .Where(row => row.OrderId == orderId)
            .OrderByDescending(row => row.CreatedAt)
            .FirstOrDefault());

    public Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken)
    {
        orders.Payments.Add(payment);
        return Task.CompletedTask;
    }

    public Task AcquireIdempotencyLockAsync(string scope, string keyHash, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task<IdempotencyRecord?> FindIdempotencyAsync(
        string scope, string keyHash, CancellationToken cancellationToken) =>
        Task.FromResult(orders.Idempotency.FirstOrDefault(row => row.Scope == scope && row.KeyHash == keyHash));

    public Task AddIdempotencyAsync(IdempotencyRecord record, CancellationToken cancellationToken)
    {
        orders.Idempotency.Add(record);
        return Task.CompletedTask;
    }

    public Task<bool> TryMarkPaymentPaidAsync(
        Guid paymentId,
        Guid? receivedBy,
        string? providerReference,
        string? providerEventId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var payment = orders.Payments.FirstOrDefault(row => row.Id == paymentId);
        if (payment is null || !payment.IsCapturable) return Task.FromResult(false);

        payment.MarkPaid(now, receivedBy, providerReference);
        return Task.FromResult(true);
    }

    public Task<bool> TryMarkPaymentFailedAsync(
        Guid paymentId, string? reason, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var payment = orders.Payments.FirstOrDefault(row => row.Id == paymentId);
        if (payment is null || !payment.IsCapturable) return Task.FromResult(false);

        payment.MarkFailed(reason, now);
        return Task.FromResult(true);
    }

    public Task<bool> TryMarkPaymentGroupPaidAsync(
        Guid paymentGroupId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var paymentGroup = orders.PaymentGroups.FirstOrDefault(row => row.Id == paymentGroupId);
        if (paymentGroup is null) return Task.FromResult(false);

        try
        {
            paymentGroup.MarkPaid(now);
            return Task.FromResult(true);
        }
        catch (BusinessRuleException)
        {
            return Task.FromResult(false);
        }
    }

    public Task LockPaymentAsync(Guid paymentId, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task BindProviderAsync(
        Guid paymentId, string provider, string? providerEventId, CancellationToken cancellationToken)
    {
        orders.Payments.FirstOrDefault(row => row.Id == paymentId)?.AttachProvider(provider);
        return Task.CompletedTask;
    }

    public Task AddLedgerAsync(FinancialTransaction transaction, CancellationToken cancellationToken)
    {
        Ledger.Add(transaction);
        return Task.CompletedTask;
    }

    public Task<bool> HasSaleLedgerAsync(
        Guid paymentId, Guid vendorOrderId, CancellationToken cancellationToken) =>
        Task.FromResult(Ledger.Any(row =>
            row.PaymentId == paymentId
            && row.VendorOrderId == vendorOrderId
            && row.Type == FinancialTransactionType.Sale));

    public Task<decimal> SumRefundedAsync(Guid paymentId, CancellationToken cancellationToken) =>
        Task.FromResult(Refunds
            .Where(row => row.PaymentId == paymentId && row.Status == RefundStatus.Completed)
            .Sum(row => row.Amount));

    public Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken)
    {
        Invoices.Add(invoice);
        return Task.CompletedTask;
    }

    public Task<Invoice?> FindSaleInvoiceAsync(Guid orderId, CancellationToken cancellationToken) =>
        Task.FromResult(Invoices.FirstOrDefault(row =>
            row.OrderId == orderId && row.Type == InvoiceType.Sale));

    public Task<(IReadOnlyList<Invoice> Items, int TotalCount)> ListInvoicesAsync(
        Guid orderId, int pageIndex, int pageSize, CancellationToken cancellationToken)
    {
        var rows = Invoices.Where(row => row.OrderId == orderId).ToArray();
        return Task.FromResult<(IReadOnlyList<Invoice>, int)>(
            (rows.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToArray(), rows.Length));
    }

    public Task AddSettlementAsync(Settlement settlement, CancellationToken cancellationToken)
    {
        Settlements.Add(settlement);
        return Task.CompletedTask;
    }

    public Task<Settlement?> FindSettlementForPeriodAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        Task.FromResult(Settlements.FirstOrDefault(row =>
            row.CompanyId == companyId && row.PeriodStart == from && row.PeriodEnd == to));

    public Task<(IReadOnlyList<Settlement> Items, int TotalCount)> ListSettlementsAsync(
        Guid? companyId,
        string? status,
        DateOnly? from,
        DateOnly? to,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var rows = Settlements
            .Where(row => companyId is null || row.CompanyId == companyId)
            .Where(row => status is null || row.Status.ToString() == status)
            .OrderByDescending(row => row.PeriodEnd)
            .ToArray();

        return Task.FromResult<(IReadOnlyList<Settlement>, int)>(
            (rows.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToArray(), rows.Length));
    }

    public Task<(IReadOnlyList<FinancialTransaction> Items, int TotalCount)> ListLedgerAsync(
        Guid companyId,
        string? type,
        DateTimeOffset? from,
        DateTimeOffset? to,
        Guid? orderId,
        Guid? settlementId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var rows = Ledger
            .Where(row => row.CompanyId == companyId)
            .Where(row => type is null || row.Type.ToString() == type)
            .Where(row => orderId is null || row.OrderId == orderId)
            .Where(row => settlementId is null || row.SettlementId == settlementId)
            .OrderByDescending(row => row.CreatedAt)
            .ToArray();

        return Task.FromResult<(IReadOnlyList<FinancialTransaction>, int)>(
            (rows.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToArray(), rows.Length));
    }

    public Task<(decimal Sales, decimal Commission, decimal Refunds, decimal Adjustments)> SumLedgerForPeriodAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var rows = Ledger.Where(row => row.CompanyId == companyId).ToArray();
        decimal Of(FinancialTransactionType type) => rows.Where(row => row.Type == type).Sum(row => row.Amount);

        return Task.FromResult((Of(FinancialTransactionType.Sale), Math.Abs(Of(FinancialTransactionType.Commission)),
            Math.Abs(Of(FinancialTransactionType.Refund)), Of(FinancialTransactionType.Adjustment)));
    }

    public Task<(IReadOnlyList<PaymentAdminRow> Items, int TotalCount)> ListAllPaymentsAsync(
        string? status,
        string? method,
        Guid? orderId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var rows = orders.Payments
            .Where(row => status is null || row.Status.ToString() == status)
            .Where(row => method is null || row.Method.ToString() == method)
            .OrderByDescending(row => row.CreatedAt)
            .Select(row => new PaymentAdminRow(
                row.Id,
                row.PaymentGroupId,
                orders.PaymentGroups.FirstOrDefault(group => group.Id == row.PaymentGroupId)?.OrderId,
                null,
                row.Status.ToString(),
                row.Method.ToString(),
                row.Amount,
                row.Currency,
                row.CreatedAt,
                row.PaidAt,
                row.ProviderReference,
                row.TransferReference,
                row.ReceivedById))
            .ToArray();

        return Task.FromResult<(IReadOnlyList<PaymentAdminRow>, int)>(
            (rows.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToArray(), rows.Length));
    }

    public Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken)
    {
        Audits.Add(audit);
        return Task.CompletedTask;
    }

    public Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken)
    {
        orders.Sequences.TryGetValue(sequence, out var current);
        orders.Sequences[sequence] = current + 1;
        return Task.FromResult(current + 1);
    }

    public Task<int> DeleteExpiredIdempotencyBatchAsync(
        DateTimeOffset cutoff, int batchSize, CancellationToken cancellationToken)
    {
        var expired = orders.Idempotency
            .Where(row => row.ExpiresAt < cutoff)
            .OrderBy(row => row.ExpiresAt)
            .Take(batchSize)
            .ToArray();

        foreach (var row in expired) orders.Idempotency.Remove(row);

        return Task.FromResult(expired.Length);
    }

    private sealed class NoopScope : ITransactionScope
    {
        public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
