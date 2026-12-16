using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Infrastructure.Persistence;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>
/// The PostgreSQL implementation of the finance port. Every money-moving decision is a conditional
/// statement or a row lock, so two requests that arrive together cannot both win.
/// </summary>
public sealed class FinanceStore(SouqSmartDbContext db) : IFinanceStore
{
    public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken) =>
        BeginAsync(cancellationToken);

    private async Task<ITransactionScope> BeginAsync(CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        return new FinanceTransactionScope(transaction);
    }

    private sealed class FinanceTransactionScope(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction)
        : ITransactionScope
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public Task<Payment?> FindPaymentAsync(Guid id, CancellationToken cancellationToken) =>
        db.Payments.FirstOrDefaultAsync(payment => payment.Id == id, cancellationToken);

    public Task<Payment?> FindPaymentSnapshotAsync(Guid id, CancellationToken cancellationToken) =>
        db.Payments.AsNoTracking().FirstOrDefaultAsync(payment => payment.Id == id, cancellationToken);

    public Task<Payment?> FindOwnedPaymentAsync(Guid customerUserId, Guid id, CancellationToken cancellationToken) =>
        (from payment in db.Payments
         join paymentGroup in db.PaymentGroups on payment.PaymentGroupId equals paymentGroup.Id
         join order in db.Orders on paymentGroup.OrderId equals order.Id
         where payment.Id == id && order.CustomerUserId == customerUserId
         select payment).FirstOrDefaultAsync(cancellationToken);

    public async Task<Payment?> FindPaymentOfCompanyAsync(Guid companyId, Guid id, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (payment is null) return null;

        var group = await db.PaymentGroups.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == payment.PaymentGroupId, cancellationToken);
        if (group?.OrderId is not { } orderId) return null;

        var belongs = await db.VendorOrders.AsNoTracking()
            .AnyAsync(row => row.OrderId == orderId && row.CompanyId == companyId, cancellationToken);

        return belongs ? payment : null;
    }

    public Task<Payment?> FindPendingPaymentAsync(Guid paymentGroupId, CancellationToken cancellationToken) =>
        db.Payments.FirstOrDefaultAsync(
            row => row.PaymentGroupId == paymentGroupId && row.Status == PaymentStatus.Pending,
            cancellationToken);

    public Task<Payment?> FindPaymentByProviderReferenceAsync(
        string provider, string reference, CancellationToken cancellationToken) =>
        db.Payments.FirstOrDefaultAsync(
            row => row.Provider == provider && row.ProviderReference == reference,
            cancellationToken);

    public async Task<IReadOnlyList<Payment>> ListPaymentsForGroupAsync(Guid paymentGroupId, CancellationToken cancellationToken) =>
        await db.Payments
            .Where(row => row.PaymentGroupId == paymentGroupId)
            .OrderByDescending(row => row.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<PaymentGroup?> FindPaymentGroupAsync(Guid id, CancellationToken cancellationToken) =>
        db.PaymentGroups.FirstOrDefaultAsync(group => group.Id == id, cancellationToken);

    public Task<PaymentGroup?> FindPaymentGroupForOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
        db.PaymentGroups
            .Where(group => group.OrderId == orderId)
            .OrderByDescending(group => group.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken)
    {
        db.Payments.Add(payment);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Same advisory-lock pattern as checkout, namespaced so a payment key and a checkout key with the
    /// same text never meet.
    /// </summary>
    public async Task AcquireIdempotencyLockAsync(string scope, string keyHash, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({scope + ":" + keyHash}, 0))",
            cancellationToken);

    public Task<IdempotencyRecord?> FindIdempotencyAsync(string scope, string keyHash, CancellationToken cancellationToken) =>
        db.IdempotencyRecords.FirstOrDefaultAsync(
            record => record.Scope == scope && record.KeyHash == keyHash, cancellationToken);

    public Task AddIdempotencyAsync(IdempotencyRecord record, CancellationToken cancellationToken)
    {
        db.IdempotencyRecords.Add(record);
        return Task.CompletedTask;
    }

    public async Task<bool> TryMarkPaymentPaidAsync(
        Guid paymentId,
        Guid? receivedBy,
        string? providerReference,
        string? providerEventId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var affected = await db.Payments
            .Where(payment => payment.Id == paymentId
                              && (payment.Status == PaymentStatus.Pending || payment.Status == PaymentStatus.Authorized))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(payment => payment.Status, PaymentStatus.Paid)
                    .SetProperty(payment => payment.PaidAt, now)
                    .SetProperty(payment => payment.UpdatedAt, now)
                    .SetProperty(
                        payment => payment.ProviderReference,
                        payment => providerReference ?? payment.ProviderReference)
                    .SetProperty(
                        payment => payment.ProviderEventId,
                        payment => providerEventId ?? payment.ProviderEventId)
                    .SetProperty(
                        payment => payment.ReceivedById,
                        payment => receivedBy ?? payment.ReceivedById),
                cancellationToken);

        return affected == 1;
    }

    public async Task<bool> TryMarkPaymentFailedAsync(
        Guid paymentId, string? reason, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var affected = await db.Payments
            .Where(payment => payment.Id == paymentId
                              && (payment.Status == PaymentStatus.Pending || payment.Status == PaymentStatus.Authorized))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(payment => payment.Status, PaymentStatus.Failed)
                    .SetProperty(payment => payment.FailedReason, reason)
                    .SetProperty(payment => payment.UpdatedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public async Task<bool> TryMarkPaymentGroupPaidAsync(
        Guid paymentGroupId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var affected = await db.PaymentGroups
            .Where(group => group.Id == paymentGroupId
                            && (group.Status == PaymentGroupStatus.Pending || group.Status == PaymentGroupStatus.Processing))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(group => group.Status, PaymentGroupStatus.Paid)
                    .SetProperty(group => group.UpdatedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public async Task LockPaymentAsync(Guid paymentId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM payments WHERE id = {paymentId} FOR UPDATE", cancellationToken);

    /// <summary>Binds the provider and the event id without loading the row (INV-42, replay detection).</summary>
    public async Task BindProviderAsync(
        Guid paymentId, string provider, string? providerEventId, CancellationToken cancellationToken) =>
        await db.Payments
            .Where(payment => payment.Id == paymentId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(payment => payment.Provider, provider)
                    .SetProperty(
                        payment => payment.ProviderEventId,
                        payment => providerEventId ?? payment.ProviderEventId),
                cancellationToken);

    public Task AddLedgerAsync(FinancialTransaction transaction, CancellationToken cancellationToken)
    {
        db.FinancialTransactions.Add(transaction);
        return Task.CompletedTask;
    }

    public Task<bool> HasSaleLedgerAsync(Guid paymentId, Guid vendorOrderId, CancellationToken cancellationToken) =>
        db.FinancialTransactions.AnyAsync(
            row => row.PaymentId == paymentId
                   && row.VendorOrderId == vendorOrderId
                   && row.Type == FinancialTransactionType.Sale,
            cancellationToken);

    public async Task<decimal> SumRefundedAsync(Guid paymentId, CancellationToken cancellationToken) =>
        await db.Refunds
            .Where(refund => refund.PaymentId == paymentId && refund.Status == RefundStatus.Completed)
            .SumAsync(refund => (decimal?)refund.Amount, cancellationToken) ?? 0m;

    public Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken)
    {
        db.Invoices.Add(invoice);
        return Task.CompletedTask;
    }

    public Task<Invoice?> FindSaleInvoiceAsync(Guid orderId, CancellationToken cancellationToken) =>
        db.Invoices.FirstOrDefaultAsync(
            invoice => invoice.OrderId == orderId && invoice.Type == InvoiceType.Sale,
            cancellationToken);

    public async Task<(IReadOnlyList<Invoice> Items, int TotalCount)> ListInvoicesAsync(
        Guid orderId, int pageIndex, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Invoices.AsNoTracking().Where(invoice => invoice.OrderId == orderId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(invoice => invoice.IssuedAt)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task AddSettlementAsync(Settlement settlement, CancellationToken cancellationToken)
    {
        db.Settlements.Add(settlement);
        return Task.CompletedTask;
    }

    public Task<Settlement?> FindSettlementForPeriodAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        db.Settlements.FirstOrDefaultAsync(
            row => row.CompanyId == companyId && row.PeriodStart == from && row.PeriodEnd == to,
            cancellationToken);

    public async Task<(IReadOnlyList<Settlement> Items, int TotalCount)> ListSettlementsAsync(
        Guid? companyId,
        string? status,
        DateOnly? from,
        DateOnly? to,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.Settlements.AsNoTracking();

        if (companyId is { } id) query = query.Where(row => row.CompanyId == id);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(row => row.Status.ToString() == status);
        if (from is { } start) query = query.Where(row => row.PeriodStart >= start);
        if (to is { } end) query = query.Where(row => row.PeriodEnd <= end);

        query = sort switch
        {
            "period" => query.OrderBy(row => row.PeriodEnd),
            "netPayable" => query.OrderByDescending(row => row.NetPayable),
            "status" => query.OrderBy(row => row.Status),
            _ => query.OrderByDescending(row => row.PeriodEnd),
        };

        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<(IReadOnlyList<FinancialTransaction> Items, int TotalCount)> ListLedgerAsync(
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
        var query = db.FinancialTransactions.AsNoTracking().Where(row => row.CompanyId == companyId);

        if (!string.IsNullOrWhiteSpace(type)) query = query.Where(row => row.Type.ToString() == type);
        if (from is { } start) query = query.Where(row => row.CreatedAt >= start);
        if (to is { } end) query = query.Where(row => row.CreatedAt <= end);
        if (orderId is { } order) query = query.Where(row => row.OrderId == order);
        if (settlementId is { } settlement) query = query.Where(row => row.SettlementId == settlement);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(row => row.CreatedAt)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task<(decimal Sales, decimal Commission, decimal Refunds, decimal Adjustments)> SumLedgerForPeriodAsync(
        Guid companyId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var end = new DateTimeOffset(to.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);

        var rows = await db.FinancialTransactions.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.CreatedAt >= start && row.CreatedAt <= end)
            .GroupBy(row => row.Type)
            .Select(group => new { Type = group.Key, Total = group.Sum(row => row.Amount) })
            .ToListAsync(cancellationToken);

        decimal Of(FinancialTransactionType type) =>
            rows.FirstOrDefault(row => row.Type == type)?.Total ?? 0m;

        // Commission and refund rows are stored as signed debits; the settlement shows both as
        // positive totals (INV-46 subtracts them), so the sign is dropped here once.
        return (Of(FinancialTransactionType.Sale), Math.Abs(Of(FinancialTransactionType.Commission)),
            Math.Abs(Of(FinancialTransactionType.Refund)), Of(FinancialTransactionType.Adjustment));
    }

    public async Task<(IReadOnlyList<PaymentAdminRow> Items, int TotalCount)> ListAllPaymentsAsync(
        string? status,
        string? method,
        Guid? orderId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = from payment in db.Payments.AsNoTracking()
                    join paymentGroup in db.PaymentGroups.AsNoTracking() on payment.PaymentGroupId equals paymentGroup.Id
                    join order in db.Orders.AsNoTracking() on paymentGroup.OrderId equals order.Id into orders
                    from order in orders.DefaultIfEmpty()
                    select new
                    {
                        Payment = payment,
                        OrderId = paymentGroup.OrderId,
                        OrderNumber = order == null ? null : order.OrderNumber,
                    };

        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(row => row.Payment.Status.ToString() == status);
        if (!string.IsNullOrWhiteSpace(method)) query = query.Where(row => row.Payment.Method.ToString() == method);
        if (orderId is { } id) query = query.Where(row => row.OrderId == id);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(row => row.Payment.CreatedAt)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(row => new PaymentAdminRow(
                row.Payment.Id,
                row.Payment.PaymentGroupId,
                row.OrderId,
                row.OrderNumber,
                row.Payment.Status.ToString(),
                row.Payment.Method.ToString(),
                row.Payment.Amount,
                row.Payment.Currency,
                row.Payment.CreatedAt,
                row.Payment.PaidAt,
                row.Payment.ProviderReference,
                row.Payment.TransferReference,
                row.Payment.ReceivedById))
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken)
    {
        db.AuditLogs.Add(audit);
        return Task.CompletedTask;
    }

    public async Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken)
    {
        var name = sequence switch
        {
            "invoice_numbers" => "invoice_numbers",
            "settlement_numbers" => "settlement_numbers",
            _ => throw new ArgumentOutOfRangeException(nameof(sequence), sequence, "unknown sequence"),
        };

        return await db.Database
            .SqlQuery<long>($"SELECT nextval({name}) AS \"Value\"")
            .SingleAsync(cancellationToken);
    }

    public async Task<int> DeleteExpiredIdempotencyBatchAsync(
        DateTimeOffset cutoff, int batchSize, CancellationToken cancellationToken)
    {
        // One batch is one transaction: a crash between batches leaves every earlier batch committed
        // and no half-deleted batch behind, and the worker simply continues on its next run.
        var ids = await db.IdempotencyRecords
            .Where(record => record.ExpiresAt < cutoff)
            .OrderBy(record => record.ExpiresAt)
            .Take(batchSize)
            .Select(record => record.Id)
            .ToListAsync(cancellationToken);

        if (ids.Count == 0) return 0;

        return await db.IdempotencyRecords
            .Where(record => ids.Contains(record.Id))
            .ExecuteDeleteAsync(cancellationToken);
    }
}
