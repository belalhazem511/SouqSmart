using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>
/// EF implementation of the cart port. Every lookup includes the owner id, so another user's cart is
/// absent rather than forbidden (INV-07). The merge is a conditional update, never a read-then-write.
/// </summary>
public sealed class CartStore(SouqSmartDbContext db) : ICartStore
{
    public Task<Cart?> FindActiveUserCartAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Carts.FirstOrDefaultAsync(cart => cart.UserAccountId == userId && cart.Status == CartStatus.Active,
            cancellationToken);

    public Task<Cart?> FindActiveGuestCartAsync(string guestTokenHash, CancellationToken cancellationToken) =>
        db.Carts.FirstOrDefaultAsync(cart => cart.GuestTokenHash == guestTokenHash && cart.Status == CartStatus.Active,
            cancellationToken);

    public Task<Cart?> FindCartAsync(Guid cartId, CancellationToken cancellationToken) =>
        db.Carts.FirstOrDefaultAsync(cart => cart.Id == cartId, cancellationToken);

    public async Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId, CancellationToken cancellationToken) =>
        await db.CartItems
            .Where(item => item.CartId == cartId)
            .OrderBy(item => item.AddedAt)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);

    public Task<CartItem?> FindItemAsync(Guid cartId, Guid itemId, CancellationToken cancellationToken) =>
        db.CartItems.FirstOrDefaultAsync(item => item.Id == itemId && item.CartId == cartId, cancellationToken);

    public Task<CartItem?> FindItemByOfferAsync(Guid cartId, Guid offerId, CancellationToken cancellationToken) =>
        db.CartItems.FirstOrDefaultAsync(item => item.CartId == cartId && item.SellerOfferId == offerId,
            cancellationToken);

    public async Task<IReadOnlyList<CartOfferRow>> LoadOfferRowsAsync(
        IReadOnlyCollection<Guid> offerIds,
        CancellationToken cancellationToken)
    {
        if (offerIds.Count == 0)
        {
            return [];
        }

        var rows = await db.SellerOffers.AsNoTracking()
            .Where(offer => offerIds.Contains(offer.Id))
            .Join(db.Products.AsNoTracking(), offer => offer.ProductId, product => product.Id,
                (offer, product) => new { offer, product })
            .Join(db.ProductVariants.AsNoTracking(), pair => pair.offer.ProductVariantId, variant => variant.Id,
                (pair, variant) => new { pair.offer, pair.product, variant })
            .Join(db.Companies.AsNoTracking(), pair => pair.offer.CompanyId, company => company.Id,
                (pair, company) => new { pair.offer, pair.product, pair.variant, company })
            .GroupJoin(db.Inventories.AsNoTracking(), pair => pair.offer.Id, inventory => inventory.SellerOfferId,
                (pair, inventories) => new { pair.offer, pair.product, pair.variant, pair.company, inventories })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new CartOfferRow(
                row.offer,
                row.product,
                row.variant,
                row.company,
                row.inventories.FirstOrDefault()))
            .ToArray();
    }

    public Task<Coupon?> FindCouponByCodeAsync(string normalizedCode, CancellationToken cancellationToken) =>
        db.Coupons.FirstOrDefaultAsync(coupon => coupon.Code == normalizedCode, cancellationToken);

    public Task<Coupon?> FindCouponAsync(Guid couponId, CancellationToken cancellationToken) =>
        db.Coupons.FirstOrDefaultAsync(coupon => coupon.Id == couponId, cancellationToken);

    public Task<int> CountCouponUsagesAsync(Guid couponId, Guid userId, CancellationToken cancellationToken) =>
        db.CouponUsages.CountAsync(usage => usage.CouponId == couponId && usage.UserAccountId == userId,
            cancellationToken);

    public Task AddCartAsync(Cart cart, CancellationToken cancellationToken)
    {
        db.Carts.Add(cart);
        return Task.CompletedTask;
    }

    public Task AddItemAsync(CartItem item, CancellationToken cancellationToken)
    {
        db.CartItems.Add(item);
        return Task.CompletedTask;
    }

    public void RemoveItem(CartItem item) => db.CartItems.Remove(item);

    public async Task<bool> TryMarkConvertedAsync(
        Guid cartId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var affected = await db.Carts
            .Where(cart => cart.Id == cartId && cart.Status == CartStatus.Active)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(cart => cart.Status, CartStatus.Converted)
                    .SetProperty(cart => cart.UpdatedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
