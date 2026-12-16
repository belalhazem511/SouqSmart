using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Features.Orders;

public sealed record MoneyDto(decimal Amount, string Currency);

public sealed record OrderSummaryDto(
    Guid Id,
    string OrderNumber,
    string Status,
    DateTimeOffset PlacedAt,
    int ItemCount,
    MoneyDto GrandTotal,
    int VendorCount,
    string PaymentStatus,
    bool CanCancel,
    bool HasOpenReturn);

public sealed record OrderItemDto(
    Guid Id,
    Guid VendorOrderId,
    Guid? ProductId,
    Guid? VariantId,
    string ProductNameAr,
    string ProductNameEn,
    string VariantNameAr,
    string VariantNameEn,
    string Sku,
    decimal UnitPrice,
    int Quantity,
    decimal Discount,
    decimal Tax,
    decimal LineTotal,
    string Currency,
    string Status);

public sealed record VendorOrderSummaryDto(
    Guid Id,
    string VendorOrderNumber,
    Guid CompanyId,
    string Status,
    decimal Subtotal,
    decimal CommissionTotal,
    decimal VendorPayableTotal,
    DateTimeOffset? ShippedAt,
    DateTimeOffset? DeliveredAt);

public sealed record OrderTotalsDto(
    decimal Subtotal,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal ShippingTotal,
    decimal GrandTotal,
    string Currency);

public sealed record OrderDetailDto(
    OrderSummaryDto Summary,
    IReadOnlyList<OrderItemDto> Items,
    IReadOnlyList<VendorOrderSummaryDto> VendorOrders,
    OrderTotalsDto Totals,
    string ShippingAddressSnapshot,
    string? PaymentStatus,
    IReadOnlyList<string> Timeline);

public sealed record OrderTrackingDto(
    Guid OrderId,
    string OrderStatus,
    IReadOnlyList<VendorOrderSummaryDto> VendorOrders,
    DateTimeOffset LastUpdatedAt);