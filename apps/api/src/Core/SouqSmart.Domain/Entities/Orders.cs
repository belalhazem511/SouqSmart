using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

public sealed class Order : AuditableEntity
{
    private Order() { }

    public string OrderNumber { get; private set; } = string.Empty;
    public Guid CustomerUserId { get; private set; }
    public Guid CustomerProfileId { get; private set; }
    public OrderStatus Status { get; private set; } = OrderStatus.PendingPayment;
    public string Currency { get; private set; } = "EGP";
    public decimal Subtotal { get; private set; }
    public decimal DiscountTotal { get; private set; }
    public decimal TaxTotal { get; private set; }
    public decimal ShippingTotal { get; private set; }
    public decimal GrandTotal { get; private set; }
    public Guid? CouponId { get; private set; }
    public string? CouponCodeSnapshot { get; private set; }
    public string ShippingAddressSnapshot { get; private set; } = "{}";
    public string? BillingAddressSnapshot { get; private set; }
    public string? CustomerNote { get; private set; }
    public DateTimeOffset PlacedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public Guid? IdempotencyRecordId { get; private set; }
    public uint Version { get; private set; }

    public static Order Create(
        string orderNumber,
        Guid customerUserId,
        Guid customerProfileId,
        string currency,
        decimal subtotal,
        decimal discountTotal,
        decimal taxTotal,
        decimal shippingTotal,
        decimal grandTotal,
        Guid? couponId,
        string? couponCodeSnapshot,
        string shippingAddressSnapshot,
        string? billingAddressSnapshot,
        string? customerNote,
        Guid? idempotencyRecordId,
        DateTimeOffset now) =>
        new()
        {
            OrderNumber = orderNumber,
            CustomerUserId = customerUserId,
            CustomerProfileId = customerProfileId,
            Currency = currency,
            Subtotal = subtotal,
            DiscountTotal = discountTotal,
            TaxTotal = taxTotal,
            ShippingTotal = shippingTotal,
            GrandTotal = grandTotal,
            CouponId = couponId,
            CouponCodeSnapshot = couponCodeSnapshot,
            ShippingAddressSnapshot = shippingAddressSnapshot,
            BillingAddressSnapshot = billingAddressSnapshot,
            CustomerNote = customerNote,
            IdempotencyRecordId = idempotencyRecordId,
            PlacedAt = now,
            CreatedAt = now,
        };

    public void SetStatus(OrderStatus status, DateTimeOffset now)
    {
        Status = status;
        if (status == OrderStatus.Cancelled) CancelledAt = now;
        if (status == OrderStatus.Completed) CompletedAt = now;
        MarkUpdated(now);
    }

    /// <summary>
    /// Derives the parent order status from its vendor orders (INV-36). The rules follow
    /// 01-status-machines.md: the parent is never ahead of its vendor orders.
    /// </summary>
    public static OrderStatus DeriveStatusFromVendorOrders(IReadOnlyList<VendorOrderStatus> statuses)
    {
        // "all" means all non-cancelled vendor orders (contract: order status derivation table).
        var open = statuses.Where(s => s != VendorOrderStatus.Cancelled).ToArray();

        if (statuses.Count == 0 || open.Length == 0)
        {
            return statuses.Count == 0 ? OrderStatus.PendingPayment : OrderStatus.Cancelled;
        }

        if (open.Any(s => s == VendorOrderStatus.PendingPayment))
        {
            return OrderStatus.PendingPayment;
        }

        if (open.All(s => s == VendorOrderStatus.Refunded))
        {
            return OrderStatus.Refunded;
        }

        if (open.All(s => s == VendorOrderStatus.Completed))
        {
            return OrderStatus.Completed;
        }

        if (open.All(s => s == VendorOrderStatus.Delivered))
        {
            return OrderStatus.Delivered;
        }

        if (open.All(s => s is VendorOrderStatus.Shipped or VendorOrderStatus.Delivered))
        {
            return OrderStatus.Shipped;
        }

        if (open.Any(s => s is VendorOrderStatus.Shipped or VendorOrderStatus.PartiallyShipped))
        {
            return OrderStatus.PartiallyShipped;
        }

        if (open.Any(s => s == VendorOrderStatus.Processing))
        {
            return OrderStatus.Processing;
        }

        if (open.All(s => s is VendorOrderStatus.Paid or VendorOrderStatus.PartiallyRefunded))
        {
            return OrderStatus.Paid;
        }

        return OrderStatus.Processing;
    }
}

public sealed class VendorOrder : AuditableEntity
{
    private VendorOrder() { }

    public Guid OrderId { get; private set; }
    public Guid CompanyId { get; private set; }
    public string VendorOrderNumber { get; private set; } = string.Empty;
    public VendorOrderStatus Status { get; private set; } = VendorOrderStatus.PendingPayment;
    public string Currency { get; private set; } = "EGP";
    public decimal Subtotal { get; private set; }
    public decimal DiscountTotal { get; private set; }
    public decimal TaxTotal { get; private set; }
    public decimal ShippingTotal { get; private set; }
    public decimal CommissionTotal { get; private set; }
    public decimal VendorPayableTotal { get; private set; }
    public decimal GrandTotal { get; private set; }
    public FulfillmentType FulfillmentType { get; private set; } = FulfillmentType.Vendor;
    public DateTimeOffset PlacedAt { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }
    public DateTimeOffset? ShippedAt { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public string? CancellationReason { get; private set; }
    public uint Version { get; private set; }

    public static VendorOrder Create(
        Guid orderId,
        Guid companyId,
        string vendorOrderNumber,
        string currency,
        decimal subtotal,
        decimal discountTotal,
        decimal taxTotal,
        decimal shippingTotal,
        decimal commissionTotal,
        decimal vendorPayableTotal,
        decimal grandTotal,
        DateTimeOffset now) =>
        new()
        {
            OrderId = orderId,
            CompanyId = companyId,
            VendorOrderNumber = vendorOrderNumber,
            Currency = currency,
            Subtotal = subtotal,
            DiscountTotal = discountTotal,
            TaxTotal = taxTotal,
            ShippingTotal = shippingTotal,
            CommissionTotal = commissionTotal,
            VendorPayableTotal = vendorPayableTotal,
            GrandTotal = grandTotal,
            PlacedAt = now,
            CreatedAt = now,
        };

    /// <summary>
    /// The vendor order state machine. A prepaid order must be Paid before it is processed. Cash on
    /// delivery is the one documented exception: its payment is collected at delivery (S8), so the
    /// vendor starts Processing while the payment is still Pending, otherwise a COD order can never
    /// be fulfilled. The caller proves the payment method; this domain method never reads a payment.
    /// </summary>
    public bool CanTransitionTo(VendorOrderStatus target, bool cashOnDelivery = false) =>
        (Status, target) switch
        {
            (VendorOrderStatus.PendingPayment, VendorOrderStatus.Processing) => cashOnDelivery,
            (VendorOrderStatus.Paid, VendorOrderStatus.Processing) => true,
            (VendorOrderStatus.Paid, VendorOrderStatus.Cancelled) => true,
            (VendorOrderStatus.Processing, VendorOrderStatus.PartiallyShipped) => true,
            (VendorOrderStatus.Processing, VendorOrderStatus.Shipped) => true,
            (VendorOrderStatus.PartiallyShipped, VendorOrderStatus.Shipped) => true,
            (VendorOrderStatus.Shipped, VendorOrderStatus.Delivered) => true,
            _ => false,
        };

    public void SetStatus(VendorOrderStatus status, DateTimeOffset now, string? reason = null)
    {
        Status = status;
        if (status == VendorOrderStatus.Processing) AcceptedAt = now;
        if (status == VendorOrderStatus.Shipped || status == VendorOrderStatus.PartiallyShipped) ShippedAt ??= now;
        if (status == VendorOrderStatus.Delivered) DeliveredAt = now;
        if (status == VendorOrderStatus.Completed) CompletedAt = now;
        if (status == VendorOrderStatus.Cancelled) { CancelledAt = now; CancellationReason = reason; }
        MarkUpdated(now);
    }
}

public sealed class OrderItem : AuditableEntity
{
    private OrderItem() { }

    public Guid OrderId { get; private set; }
    public Guid VendorOrderId { get; private set; }
    /// <summary>Null for a quotation line that carries no catalog offer (service/description line).</summary>
    public Guid? SellerOfferId { get; private set; }
    public Guid? ProductId { get; private set; }
    public Guid? ProductVariantId { get; private set; }
    public string ProductNameAr { get; private set; } = string.Empty;
    public string ProductNameEn { get; private set; } = string.Empty;
    public string VariantNameAr { get; private set; } = string.Empty;
    public string VariantNameEn { get; private set; } = string.Empty;
    public string Sku { get; private set; } = string.Empty;
    public string AttributesSnapshot { get; private set; } = "{}";
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal? TaxRate { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal? CommissionRate { get; private set; }
    public decimal CommissionAmount { get; private set; }
    public decimal LineTotal { get; private set; }
    public string Currency { get; private set; } = "EGP";
    public OrderItemStatus Status { get; private set; } = OrderItemStatus.Ordered;
    public uint Version { get; private set; }

    public static OrderItem Create(
        Guid orderId,
        Guid vendorOrderId,
        Guid? sellerOfferId,
        Guid? productId,
        Guid? productVariantId,
        string productNameAr,
        string productNameEn,
        string variantNameAr,
        string variantNameEn,
        string sku,
        string attributesSnapshot,
        decimal unitPrice,
        int quantity,
        decimal discountAmount,
        decimal? taxRate,
        decimal taxAmount,
        decimal? commissionRate,
        decimal commissionAmount,
        decimal lineTotal,
        string currency) =>
        new()
        {
            OrderId = orderId,
            VendorOrderId = vendorOrderId,
            SellerOfferId = sellerOfferId,
            ProductId = productId,
            ProductVariantId = productVariantId,
            ProductNameAr = productNameAr,
            ProductNameEn = productNameEn,
            VariantNameAr = variantNameAr,
            VariantNameEn = variantNameEn,
            Sku = sku,
            AttributesSnapshot = attributesSnapshot,
            UnitPrice = unitPrice,
            Quantity = quantity,
            DiscountAmount = discountAmount,
            TaxRate = taxRate,
            TaxAmount = taxAmount,
            CommissionRate = commissionRate,
            CommissionAmount = commissionAmount,
            LineTotal = lineTotal,
            Currency = currency,
            CreatedAt = DateTimeOffset.UtcNow,
        };
}

public sealed class OrderStatusHistory : AuditableEntity
{
    private OrderStatusHistory() { }

    public Guid? OrderId { get; private set; }
    public Guid? VendorOrderId { get; private set; }
    public string FromStatus { get; private set; } = string.Empty;
    public string ToStatus { get; private set; } = string.Empty;
    public Guid? ActorUserId { get; private set; }
    public string? Reason { get; private set; }

    public static OrderStatusHistory ForOrder(
        Guid orderId,
        string fromStatus,
        string toStatus,
        Guid? actorUserId,
        string? reason,
        DateTimeOffset now) =>
        new()
        {
            OrderId = orderId,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            ActorUserId = actorUserId,
            Reason = reason,
            CreatedAt = now,
        };

    public static OrderStatusHistory ForVendorOrder(
        Guid vendorOrderId,
        string fromStatus,
        string toStatus,
        Guid? actorUserId,
        string? reason,
        DateTimeOffset now) =>
        new()
        {
            VendorOrderId = vendorOrderId,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            ActorUserId = actorUserId,
            Reason = reason,
            CreatedAt = now,
        };
}