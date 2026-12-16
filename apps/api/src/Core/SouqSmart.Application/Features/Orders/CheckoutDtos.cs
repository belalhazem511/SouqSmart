namespace SouqSmart.Application.Features.Orders;

public sealed record CheckoutValidationItemDto(
    Guid CartItemId,
    Guid OfferId,
    bool IsAvailable,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal,
    IReadOnlyList<string> Issues);

public sealed record CheckoutValidationDto(
    bool Valid,
    IReadOnlyList<CheckoutValidationItemDto> Items,
    CartSummaryDtoForCheckout Totals,
    IReadOnlyList<string> Blockers,
    IReadOnlyList<string> PriceChanges,
    int ExpiresInSeconds);

public sealed record CartSummaryDtoForCheckout(
    int ItemCount,
    decimal Subtotal,
    decimal Discount,
    decimal GrandTotal,
    string Currency);

public sealed record ShippingOptionDto(
    Guid Id,
    Guid? CompanyId,
    string? CompanyNameAr,
    string? CompanyNameEn,
    string Method,
    decimal Price,
    int MinDays,
    int MaxDays,
    bool IsFree,
    bool CodAvailable);

public sealed record CheckoutConfirmationDto(
    Guid OrderId,
    string OrderNumber,
    string Status,
    decimal GrandTotal,
    Guid PaymentGroupId,
    DateTimeOffset ReservationExpiresAt,
    IReadOnlyList<VendorOrderSummaryDto> VendorOrders);