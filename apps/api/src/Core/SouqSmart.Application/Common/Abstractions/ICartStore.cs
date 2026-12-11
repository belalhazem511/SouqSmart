using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>An offer with the product, variant, company and stock the cart read model needs.</summary>
public sealed record CartOfferRow(
    SellerOffer Offer,
    Product Product,
    ProductVariant Variant,
    Company Company,
    Inventory? Inventory);

/// <summary>
/// The cart port. Every read is scoped by the id the caller owns (user id or guest token hash), so
/// a foreign cart is simply absent (INV-07/INV-20). The merge transition is conditional in the
/// store, because only one caller may convert a guest cart (RACE-16).
/// </summary>
public interface ICartStore
{
    Task<Cart?> FindActiveUserCartAsync(Guid userId, CancellationToken cancellationToken);

    Task<Cart?> FindActiveGuestCartAsync(string guestTokenHash, CancellationToken cancellationToken);

    Task<Cart?> FindCartAsync(Guid cartId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId, CancellationToken cancellationToken);

    Task<CartItem?> FindItemAsync(Guid cartId, Guid itemId, CancellationToken cancellationToken);

    Task<CartItem?> FindItemByOfferAsync(Guid cartId, Guid offerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CartOfferRow>> LoadOfferRowsAsync(
        IReadOnlyCollection<Guid> offerIds,
        CancellationToken cancellationToken);

    Task<Coupon?> FindCouponByCodeAsync(string normalizedCode, CancellationToken cancellationToken);

    Task<Coupon?> FindCouponAsync(Guid couponId, CancellationToken cancellationToken);

    Task<int> CountCouponUsagesAsync(Guid couponId, Guid userId, CancellationToken cancellationToken);

    Task AddCartAsync(Cart cart, CancellationToken cancellationToken);

    Task AddItemAsync(CartItem item, CancellationToken cancellationToken);

    void RemoveItem(CartItem item);

    /// <summary>`Active → Converted` with a conditional update; false means another caller won.</summary>
    Task<bool> TryMarkConvertedAsync(Guid cartId, DateTimeOffset now, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
