using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Common.Abstractions;

public interface IOrderStore
{
    Task<Order?> FindByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Order?> FindByNumberAsync(string number, CancellationToken cancellationToken);
    Task<Order?> FindOwnedAsync(Guid customerUserId, Guid id, CancellationToken cancellationToken);
    Task UpdateOrderAsync(Order order, CancellationToken cancellationToken);
    Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken);

    /// <summary>Serializes concurrent requests that share one idempotency key (RACE-03).</summary>
    Task AcquireCheckoutLockAsync(string keyHash, CancellationToken cancellationToken);

    /// <summary>Claims the parent-only `PendingPayment → Cancelled` transition; false means another caller won.</summary>
    Task<bool> TryMarkOrderCancelledAsync(Guid orderId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Conditional parent recalculation (INV-36); false means the row moved meanwhile.</summary>
    Task<bool> TryUpdateOrderStatusAsync(
        Guid orderId,
        string fromStatus,
        string toStatus,
        DateTimeOffset now,
        CancellationToken cancellationToken);
    Task<(IReadOnlyList<Order> Items, int TotalCount)> ListCustomerAsync(
        Guid customerUserId,
        string? status,
        DateTimeOffset? from,
        DateTimeOffset? to,
        string? query,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);
    Task AddAsync(Order order, CancellationToken cancellationToken);
    Task AddRangeAsync(
        IEnumerable<VendorOrder> vendorOrders,
        IEnumerable<OrderItem> items,
        IEnumerable<OrderStatusHistory> history,
        CancellationToken cancellationToken);
    Task AddPaymentGroupAsync(PaymentGroup group, CancellationToken cancellationToken);
    Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken);
    Task AddIdempotencyAsync(IdempotencyRecord record, CancellationToken cancellationToken);
    Task<IdempotencyRecord?> FindIdempotencyAsync(string scope, string keyHash, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<(IReadOnlyList<VendorOrder> Items, int TotalCount)> ListVendorOrdersAsync(
        Guid companyId,
        string? status,
        DateTimeOffset? from,
        DateTimeOffset? to,
        string? query,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);
    Task<VendorOrder?> FindVendorOrderAsync(Guid id, Guid companyId, CancellationToken cancellationToken);
    Task<VendorOrder?> FindVendorOrderByIdAsync(Guid id, CancellationToken cancellationToken);
    Task UpdateVendorOrderAsync(VendorOrder vendorOrder, CancellationToken cancellationToken);

    /// <summary>Conditional vendor transition; false means the state or the owner moved meanwhile.</summary>
    Task<bool> TryTransitionVendorOrderAsync(
        Guid vendorOrderId,
        Guid companyId,
        string fromStatus,
        string toStatus,
        DateTimeOffset now,
        string? reason,
        CancellationToken cancellationToken);
    Task AddStatusHistoryAsync(OrderStatusHistory history, CancellationToken cancellationToken);
    Task AddShipmentAsync(Shipment shipment, CancellationToken cancellationToken);
    Task<Shipment?> FindShipmentAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<OrderItem>> ListOrderItemsAsync(Guid orderId, CancellationToken cancellationToken);
    Task<IReadOnlyList<VendorOrder>> ListVendorOrdersByOrderAsync(Guid orderId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ShippingRate>> ListShippingRatesAsync(string governorate, string city, CancellationToken cancellationToken);
    Task<IReadOnlyList<Order>> ListPendingPaymentOrdersOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken);
    Task<int> TryIncrementCouponAsync(Guid couponId, Guid userId, CancellationToken cancellationToken);
    Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken);
    Task AddCouponUsageAsync(CouponUsage usage, CancellationToken cancellationToken);
}