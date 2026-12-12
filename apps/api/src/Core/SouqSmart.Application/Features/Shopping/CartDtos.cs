using SouqSmart.Application.Features.Catalog;

namespace SouqSmart.Application.Features.Shopping;

/// <summary>
/// The cart as the contract defines it: groups per company, display-only prices (INV-23) and a
/// warning row for every line that cannot be bought right now (INV-24). An absent cart is an empty
/// DTO, never a `404`.
/// </summary>
public sealed record CartDto(
    Guid Id,
    string OwnerType,
    CartGroupDto[] Groups,
    AppliedCouponDto? Coupon,
    CartSummaryDto Summary,
    CartWarningDto[] Warnings,
    DateTimeOffset? UpdatedAt,
    uint Version);

public sealed record CartGroupDto(
    Guid CompanyId,
    string CompanySlug,
    string CompanyNameAr,
    string CompanyNameEn,
    CartItemDto[] Items,
    MoneyDto Subtotal,
    bool Available);

public sealed record CartItemDto(
    Guid Id,
    Guid OfferId,
    Guid ProductId,
    Guid VariantId,
    string Sku,
    string NameAr,
    string NameEn,
    MoneyDto UnitPrice,
    int Quantity,
    MoneyDto LineTotal,
    int MinOrderQuantity,
    int? MaxOrderQuantity,
    int AvailableQuantity,
    bool IsAvailable,
    string? UnavailableReason);

public sealed record CartSummaryDto(
    int ItemCount,
    MoneyDto Subtotal,
    MoneyDto Discount,
    MoneyDto? Tax,
    MoneyDto? Shipping,
    MoneyDto GrandTotal,
    string Currency);

public sealed record CartWarningDto(
    string Code,
    Guid? ItemId,
    string MessageAr,
    string MessageEn);

public sealed record AppliedCouponDto(
    Guid Id,
    string Code,
    string DiscountType,
    decimal Value,
    MoneyDto Discount);

public sealed record AddCartItemRequest(Guid OfferId, int Quantity, bool Replace);

public sealed record UpdateCartItemRequest(int Quantity);

public sealed record MergeCartRequest(string? Strategy);

public sealed record ApplyCouponRequest(string Code);

/// <summary>What the wishlist route returns: the saved line plus the product summary it needs.</summary>
public sealed record WishlistItemDto(
    Guid Id,
    Guid ProductId,
    string ProductSlug,
    string ProductNameAr,
    string ProductNameEn,
    Guid VariantId,
    string Sku,
    string VariantNameAr,
    string VariantNameEn,
    ProductCardDto ProductCard,
    MoneyDto? PriceWhenAdded,
    MoneyDto? CurrentPrice,
    bool PriceDropped,
    int AvailableQuantity,
    bool InStock,
    DateTimeOffset AddedAt);

public sealed record AddWishlistItemRequest(Guid ProductId, Guid? VariantId);
