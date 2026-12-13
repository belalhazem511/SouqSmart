using System.Linq;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Tests.S6;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Tests.S7;

public sealed class InMemoryOrderStore(InMemoryCartStore carts) : IOrderStore
{
    public List<Order> Orders { get; } = [];
    public List<VendorOrder> VendorOrders { get; } = [];
    public List<OrderItem> Items { get; } = [];
    public List<OrderStatusHistory> History { get; } = [];
    public List<PaymentGroup> PaymentGroups { get; } = [];
    public List<Payment> Payments { get; } = [];
    public List<IdempotencyRecord> Idempotency { get; } = [];
    public List<Shipment> Shipments { get; } = [];
    public List<ShippingRate> ShippingRates { get; } = [];
    public Dictionary<string, long> Sequences { get; } = new();

    public Task<Order?> FindByIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Orders.FirstOrDefault(o => o.Id == id));
    public Task<Order?> FindByNumberAsync(string number, CancellationToken ct) =>
        Task.FromResult(Orders.FirstOrDefault(o => o.OrderNumber == number));
    public Task<Order?> FindOwnedAsync(Guid customerUserId, Guid id, CancellationToken ct) =>
        Task.FromResult(Orders.FirstOrDefault(o => o.Id == id && o.CustomerUserId == customerUserId));
    public Task UpdateOrderAsync(Order order, CancellationToken ct)
    {
        var idx = Orders.FindIndex(o => o.Id == order.Id);
        if (idx >= 0) Orders[idx] = order;
        return Task.CompletedTask;
    }
    public Task<(IReadOnlyList<Order> Items, int TotalCount)> ListCustomerAsync(
        Guid customerUserId, string? status, DateTimeOffset? from, DateTimeOffset? to, string? query, string sort,
        int pageIndex, int pageSize, CancellationToken ct)
    {
        var q = Orders.Where(o => o.CustomerUserId == customerUserId);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(o => o.Status.ToString() == status);
        if (from.HasValue) q = q.Where(o => o.PlacedAt >= from.Value);
        if (to.HasValue) q = q.Where(o => o.PlacedAt <= to.Value);
        if (!string.IsNullOrWhiteSpace(query)) q = q.Where(o => o.OrderNumber.Contains(query, StringComparison.OrdinalIgnoreCase));
        var arr = q.OrderByDescending(o => o.PlacedAt).ToArray();
        var page = arr.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToArray();
        return Task.FromResult<(IReadOnlyList<Order>, int)>((page, arr.Length));
    }
    public Task AddAsync(Order order, CancellationToken ct) { Orders.Add(order); return Task.CompletedTask; }
    public Task AddRangeAsync(IEnumerable<VendorOrder> vendorOrders, IEnumerable<OrderItem> items, IEnumerable<OrderStatusHistory> history, CancellationToken ct)
    {
        VendorOrders.AddRange(vendorOrders);
        Items.AddRange(items);
        History.AddRange(history);
        return Task.CompletedTask;
    }
    public Task AddPaymentGroupAsync(PaymentGroup group, CancellationToken ct) { PaymentGroups.Add(group); return Task.CompletedTask; }
    public Task AddPaymentAsync(Payment payment, CancellationToken ct) { Payments.Add(payment); return Task.CompletedTask; }
    public Task AddIdempotencyAsync(IdempotencyRecord record, CancellationToken ct) { Idempotency.Add(record); return Task.CompletedTask; }
    public Task<IdempotencyRecord?> FindIdempotencyAsync(string scope, string keyHash, CancellationToken ct) =>
        Task.FromResult(Idempotency.FirstOrDefault(r => r.Scope == scope && r.KeyHash == keyHash));
    public Task SaveChangesAsync(CancellationToken ct) => Task.CompletedTask;
    public Task<ITransactionScope> BeginTransactionAsync(CancellationToken ct) => Task.FromResult<ITransactionScope>(new InMemoryTransactionScope());
    public Task AcquireCheckoutLockAsync(string keyHash, CancellationToken ct) => Task.CompletedTask;
    public Task<bool> TryMarkOrderCancelledAsync(Guid orderId, DateTimeOffset now, CancellationToken ct)
    {
        var order = Orders.FirstOrDefault(o => o.Id == orderId && o.Status == OrderStatus.PendingPayment);
        if (order is null) return Task.FromResult(false);
        order.SetStatus(OrderStatus.Cancelled, now);
        return Task.FromResult(true);
    }
    public Task<bool> TryUpdateOrderStatusAsync(Guid orderId, string fromStatus, string toStatus, DateTimeOffset now, CancellationToken ct)
    {
        var order = Orders.FirstOrDefault(o => o.Id == orderId && o.Status.ToString() == fromStatus);
        if (order is null) return Task.FromResult(false);
        order.SetStatus(Enum.Parse<OrderStatus>(toStatus, true), now);
        return Task.FromResult(true);
    }
    public Task<bool> TryTransitionVendorOrderAsync(Guid vendorOrderId, Guid companyId, string fromStatus, string toStatus, DateTimeOffset now, string? reason, CancellationToken ct)
    {
        var vendorOrder = VendorOrders.FirstOrDefault(v => v.Id == vendorOrderId
                                                            && v.CompanyId == companyId
                                                            && v.Status.ToString() == fromStatus);
        if (vendorOrder is null) return Task.FromResult(false);
        vendorOrder.SetStatus(Enum.Parse<VendorOrderStatus>(toStatus, true), now, reason);
        return Task.FromResult(true);
    }

    public Task<(IReadOnlyList<VendorOrder> Items, int TotalCount)> ListVendorOrdersAsync(
        Guid companyId, string? status, DateTimeOffset? from, DateTimeOffset? to, string? query, string sort,
        int pageIndex, int pageSize, CancellationToken ct)
    {
        var q = VendorOrders.Where(v => v.CompanyId == companyId);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(v => v.Status.ToString() == status);
        var arr = q.OrderByDescending(v => v.CreatedAt).ToArray();
        var page = arr.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToArray();
        return Task.FromResult<(IReadOnlyList<VendorOrder>, int)>((page, arr.Length));
    }
    public Task<VendorOrder?> FindVendorOrderAsync(Guid id, Guid companyId, CancellationToken ct) =>
        Task.FromResult(VendorOrders.FirstOrDefault(v => v.Id == id && v.CompanyId == companyId));
    public Task<VendorOrder?> FindVendorOrderByIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(VendorOrders.FirstOrDefault(v => v.Id == id));
    public Task UpdateVendorOrderAsync(VendorOrder vendorOrder, CancellationToken ct)
    {
        var idx = VendorOrders.FindIndex(v => v.Id == vendorOrder.Id);
        if (idx >= 0) VendorOrders[idx] = vendorOrder;
        return Task.CompletedTask;
    }
    public Task AddStatusHistoryAsync(OrderStatusHistory history, CancellationToken ct) { History.Add(history); return Task.CompletedTask; }
    public Task AddShipmentAsync(Shipment shipment, CancellationToken ct) { Shipments.Add(shipment); return Task.CompletedTask; }
    public Task<Shipment?> FindShipmentAsync(Guid id, CancellationToken ct) => Task.FromResult(Shipments.FirstOrDefault(s => s.Id == id));
    public Task<IReadOnlyList<OrderItem>> ListOrderItemsAsync(Guid orderId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<OrderItem>>(Items.Where(i => i.OrderId == orderId).ToArray());
    public Task<IReadOnlyList<VendorOrder>> ListVendorOrdersByOrderAsync(Guid orderId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<VendorOrder>>(VendorOrders.Where(v => v.OrderId == orderId).ToArray());
    public Task<IReadOnlyList<ShippingRate>> ListShippingRatesAsync(string governorate, string city, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ShippingRate>>(ShippingRates.Where(r => r.Governorate == governorate && r.City == city).ToArray());
    public Task<IReadOnlyList<Order>> ListPendingPaymentOrdersOlderThanAsync(DateTimeOffset cutoff, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Order>>(Orders.Where(o => o.Status == OrderStatus.PendingPayment && o.PlacedAt <= cutoff).ToArray());
    public Task<int> TryIncrementCouponAsync(Guid couponId, Guid userId, CancellationToken ct)
    {
        var coupon = carts.Coupons.FirstOrDefault(c => c.Id == couponId);
        if (coupon is null) return Task.FromResult(0);
        if (coupon.MaxRedemptions.HasValue && coupon.RedeemedCount >= coupon.MaxRedemptions.Value) return Task.FromResult(0);
        if (coupon.MaxPerUser.HasValue
            && carts.Usages.Count(u => u.CouponId == couponId && u.UserAccountId == userId) >= coupon.MaxPerUser.Value)
        {
            return Task.FromResult(0);
        }
        typeof(Coupon).GetProperty("RedeemedCount")!.GetSetMethod(true)!.Invoke(coupon, new object[] { coupon.RedeemedCount + 1 });
        return Task.FromResult(1);
    }
    public Task<long> NextSequenceAsync(string sequence, CancellationToken ct)
    {
        Sequences.TryGetValue(sequence, out var current);
        current++;
        Sequences[sequence] = current;
        return Task.FromResult(current);
    }
    public Task AddCouponUsageAsync(CouponUsage usage, CancellationToken ct)
    {
        carts.Usages.Add(usage);
        return Task.CompletedTask;
    }
}