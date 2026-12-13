using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Stores;

public sealed class OrderStore(SouqSmartDbContext db) : IOrderStore
{
    public Task<Order?> FindByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Orders.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task UpdateOrderAsync(Order order, CancellationToken cancellationToken)
    {
        db.Orders.Update(order);
        return Task.CompletedTask;
    }

    public Task<Order?> FindByNumberAsync(string number, CancellationToken cancellationToken) =>
        db.Orders.AsNoTracking().FirstOrDefaultAsync(x => x.OrderNumber == number, cancellationToken);

    public Task<Order?> FindOwnedAsync(Guid customerUserId, Guid id, CancellationToken cancellationToken) =>
        db.Orders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.CustomerUserId == customerUserId, cancellationToken);

    public async Task<(IReadOnlyList<Order> Items, int TotalCount)> ListCustomerAsync(
        Guid customerUserId,
        string? status,
        DateTimeOffset? from,
        DateTimeOffset? to,
        string? query,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var q = db.Orders.AsNoTracking().Where(x => x.CustomerUserId == customerUserId);
        if (!string.IsNullOrWhiteSpace(status))
        {
            q = q.Where(x => x.Status.ToString() == status);
        }
        if (from.HasValue) q = q.Where(x => x.PlacedAt >= from.Value);
        if (to.HasValue) q = q.Where(x => x.PlacedAt <= to.Value);
        if (!string.IsNullOrWhiteSpace(query))
        {
            q = q.Where(x => x.OrderNumber.Contains(query));
        }
        var total = await q.CountAsync(cancellationToken);
        var items = await q.OrderByDescending(x => x.PlacedAt).Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public Task AddAsync(Order order, CancellationToken cancellationToken)
    {
        db.Orders.Add(order);
        return Task.CompletedTask;
    }

    public Task AddRangeAsync(IEnumerable<VendorOrder> vendorOrders, IEnumerable<OrderItem> items, IEnumerable<OrderStatusHistory> history, CancellationToken cancellationToken)
    {
        db.VendorOrders.AddRange(vendorOrders);
        db.OrderItems.AddRange(items);
        db.OrderStatusHistories.AddRange(history);
        return Task.CompletedTask;
    }

    public Task AddPaymentGroupAsync(PaymentGroup group, CancellationToken cancellationToken)
    {
        db.PaymentGroups.Add(group);
        return Task.CompletedTask;
    }

    public Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken)
    {
        db.Payments.Add(payment);
        return Task.CompletedTask;
    }

    public Task AddIdempotencyAsync(IdempotencyRecord record, CancellationToken cancellationToken)
    {
        db.IdempotencyRecords.Add(record);
        return Task.CompletedTask;
    }

    public Task<IdempotencyRecord?> FindIdempotencyAsync(string scope, string keyHash, CancellationToken cancellationToken) =>
        db.IdempotencyRecords.FirstOrDefaultAsync(x => x.Scope == scope && x.KeyHash == keyHash, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        return new EfTransactionScope(transaction);
    }

    /// <summary>
    /// One transaction-scoped advisory lock per key: concurrent retries of the same checkout wait here,
    /// so the loser re-reads the completed record instead of failing or writing a second order.
    /// </summary>
    public async Task AcquireCheckoutLockAsync(string keyHash, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({"checkout.confirm:" + keyHash}, 0))",
            cancellationToken);

    public async Task<bool> TryMarkOrderCancelledAsync(
        Guid orderId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var affected = await db.Orders
            .Where(order => order.Id == orderId && order.Status == Domain.Enums.OrderStatus.PendingPayment)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(order => order.Status, Domain.Enums.OrderStatus.Cancelled)
                    .SetProperty(order => order.CancelledAt, now)
                    .SetProperty(order => order.UpdatedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public async Task<bool> TryUpdateOrderStatusAsync(
        Guid orderId,
        string fromStatus,
        string toStatus,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var from = Enum.Parse<Domain.Enums.OrderStatus>(fromStatus, true);
        var to = Enum.Parse<Domain.Enums.OrderStatus>(toStatus, true);

        var affected = await db.Orders
            .Where(order => order.Id == orderId && order.Status == from)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(order => order.Status, to)
                    .SetProperty(order => order.UpdatedAt, now)
                    .SetProperty(
                        order => order.CancelledAt,
                        order => to == Domain.Enums.OrderStatus.Cancelled ? now : order.CancelledAt)
                    .SetProperty(
                        order => order.CompletedAt,
                        order => to == Domain.Enums.OrderStatus.Completed ? now : order.CompletedAt),
                cancellationToken);

        return affected == 1;
    }

    private sealed class EfTransactionScope(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction) : ITransactionScope
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    public async Task<(IReadOnlyList<VendorOrder> Items, int TotalCount)> ListVendorOrdersAsync(
        Guid companyId,
        string? status,
        DateTimeOffset? from,
        DateTimeOffset? to,
        string? query,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var q = db.VendorOrders.AsNoTracking().Where(x => x.CompanyId == companyId);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status.ToString() == status);
        if (from.HasValue) q = q.Where(x => x.PlacedAt >= from.Value);
        if (to.HasValue) q = q.Where(x => x.PlacedAt <= to.Value);
        if (!string.IsNullOrWhiteSpace(query)) q = q.Where(x => x.VendorOrderNumber.Contains(query));
        var total = await q.CountAsync(cancellationToken);
        var items = await q.OrderByDescending(x => x.PlacedAt).Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public Task<VendorOrder?> FindVendorOrderAsync(Guid id, Guid companyId, CancellationToken cancellationToken) =>
        db.VendorOrders.FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == companyId, cancellationToken);

    public Task<VendorOrder?> FindVendorOrderByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.VendorOrders.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task UpdateVendorOrderAsync(VendorOrder vendorOrder, CancellationToken cancellationToken)
    {
        db.VendorOrders.Update(vendorOrder);
        return Task.CompletedTask;
    }

    public async Task<bool> TryTransitionVendorOrderAsync(
        Guid vendorOrderId,
        Guid companyId,
        string fromStatus,
        string toStatus,
        DateTimeOffset now,
        string? reason,
        CancellationToken cancellationToken)
    {
        var from = Enum.Parse<Domain.Enums.VendorOrderStatus>(fromStatus, true);
        var to = Enum.Parse<Domain.Enums.VendorOrderStatus>(toStatus, true);

        // One statement claims the row and stamps the transition. A concurrent writer with a stale
        // "from" state matches no row, so a cancelled order can never be shipped afterwards.
        var affected = await db.VendorOrders
            .Where(order => order.Id == vendorOrderId
                            && order.CompanyId == companyId
                            && order.Status == from)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(order => order.Status, to)
                    .SetProperty(order => order.UpdatedAt, now)
                    .SetProperty(
                        order => order.AcceptedAt,
                        order => to == Domain.Enums.VendorOrderStatus.Processing ? now : order.AcceptedAt)
                    .SetProperty(
                        order => order.ShippedAt,
                        order => (to == Domain.Enums.VendorOrderStatus.Shipped
                                  || to == Domain.Enums.VendorOrderStatus.PartiallyShipped)
                                 && order.ShippedAt == null
                            ? now
                            : order.ShippedAt)
                    .SetProperty(
                        order => order.DeliveredAt,
                        order => to == Domain.Enums.VendorOrderStatus.Delivered ? now : order.DeliveredAt)
                    .SetProperty(
                        order => order.CompletedAt,
                        order => to == Domain.Enums.VendorOrderStatus.Completed ? now : order.CompletedAt)
                    .SetProperty(
                        order => order.CancelledAt,
                        order => to == Domain.Enums.VendorOrderStatus.Cancelled ? now : order.CancelledAt)
                    .SetProperty(
                        order => order.CancellationReason,
                        order => to == Domain.Enums.VendorOrderStatus.Cancelled ? reason : order.CancellationReason),
                cancellationToken);

        return affected == 1;
    }

    public Task AddStatusHistoryAsync(OrderStatusHistory history, CancellationToken cancellationToken)
    {
        db.OrderStatusHistories.Add(history);
        return Task.CompletedTask;
    }

    public Task AddShipmentAsync(Shipment shipment, CancellationToken cancellationToken)
    {
        db.Shipments.Add(shipment);
        return Task.CompletedTask;
    }

    public Task<Shipment?> FindShipmentAsync(Guid id, CancellationToken cancellationToken) =>
        db.Shipments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<IReadOnlyList<OrderItem>> ListOrderItemsAsync(Guid orderId, CancellationToken cancellationToken) =>
        db.OrderItems.AsNoTracking().Where(x => x.OrderId == orderId).ToListAsync(cancellationToken).ContinueWith(t => (IReadOnlyList<OrderItem>)t.Result);

    public Task<IReadOnlyList<VendorOrder>> ListVendorOrdersByOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
        db.VendorOrders.AsNoTracking().Where(x => x.OrderId == orderId).ToListAsync(cancellationToken).ContinueWith(t => (IReadOnlyList<VendorOrder>)t.Result);

    public Task<IReadOnlyList<ShippingRate>> ListShippingRatesAsync(string governorate, string city, CancellationToken cancellationToken) =>
        db.ShippingRates.AsNoTracking()
            .Where(x => x.IsActive && x.Governorate == governorate && (x.City == "" || x.City == city))
            .ToListAsync(cancellationToken)
            .ContinueWith(t => (IReadOnlyList<ShippingRate>)t.Result);

    public Task<IReadOnlyList<Order>> ListPendingPaymentOrdersOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken) =>
        db.Orders.Where(x => x.Status == Domain.Enums.OrderStatus.PendingPayment && x.PlacedAt <= cutoff)
            .ToListAsync(cancellationToken)
            .ContinueWith(t => (IReadOnlyList<Order>)t.Result);

    /// <summary>
    /// RACE-08: the cap and the per-user cap are one conditional statement, so concurrent checkouts
    /// can never take the same last redemption. The per-user count reads committed usages; the
    /// one-active-cart rule plus the cart claim keep two checkouts of one user from overlapping.
    /// </summary>
    public async Task<int> TryIncrementCouponAsync(
        Guid couponId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE coupons
             SET redeemed_count = redeemed_count + 1
             WHERE id = {couponId}
               AND (max_redemptions IS NULL OR redeemed_count < max_redemptions)
               AND (max_per_user IS NULL
                    OR (SELECT COUNT(*) FROM coupon_usages
                        WHERE coupon_id = {couponId} AND user_account_id = {userId}) < max_per_user)
             """,
            cancellationToken);
    }

    public async Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken)
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync(cancellationToken);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT nextval('{sequence}')";
        var result = await cmd.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(result);
    }

    public Task AddCouponUsageAsync(CouponUsage usage, CancellationToken cancellationToken)
    {
        db.CouponUsages.Add(usage);
        return Task.CompletedTask;
    }
}