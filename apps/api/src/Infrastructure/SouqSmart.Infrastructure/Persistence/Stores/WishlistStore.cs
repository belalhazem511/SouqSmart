using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>
/// EF wishlist port. Every read and write is scoped by the owner id, so a foreign row is absent
/// (INV-07). Prices and stock are recomputed from the live offers on every read; the stored snapshot
/// is only the "when added" comparison point.
/// </summary>
public sealed class WishlistStore(SouqSmartDbContext db) : IWishlistStore
{
    public async Task<IReadOnlyList<WishlistRow>> ListAsync(
        Guid userId,
        DateTimeOffset? beforeAt,
        Guid? beforeId,
        int limit,
        CancellationToken cancellationToken)
    {
        var query = db.WishlistItems.AsNoTracking()
            .Where(item => item.UserAccountId == userId);

        if (beforeAt is { } at && beforeId is { } id)
        {
            query = query.Where(item => item.CreatedAt < at
                                        || (item.CreatedAt == at && item.Id.CompareTo(id) < 0));
        }

        var items = await query
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

        if (items.Count == 0)
        {
            return [];
        }

        var variantIds = items.Select(item => item.ProductVariantId).Distinct().ToArray();

        var variants = await db.ProductVariants.AsNoTracking()
            .Where(variant => variantIds.Contains(variant.Id))
            .ToDictionaryAsync(variant => variant.Id, cancellationToken);

        var productIds = variants.Values.Select(variant => variant.ProductId).Distinct().ToArray();
        var products = await db.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id, cancellationToken);

        var prices = await db.SellerOffers.AsNoTracking()
            .Where(offer => variantIds.Contains(offer.ProductVariantId)
                            && offer.Status == OfferStatus.Active
                            && offer.ArchivedAt == null)
            .GroupBy(offer => offer.ProductVariantId)
            .Select(group => new { VariantId = group.Key, Price = group.Min(offer => offer.Price) })
            .ToDictionaryAsync(row => row.VariantId, row => row.Price, cancellationToken);

        var stock = await db.SellerOffers.AsNoTracking()
            .Where(offer => variantIds.Contains(offer.ProductVariantId)
                            && offer.Status == OfferStatus.Active
                            && offer.ArchivedAt == null)
            .Join(db.Inventories.AsNoTracking(), offer => offer.Id, inventory => inventory.SellerOfferId,
                (offer, inventory) => new { offer.ProductVariantId, inventory.QuantityOnHand, inventory.QuantityReserved })
            .GroupBy(row => row.ProductVariantId)
            .Select(group => new
            {
                VariantId = group.Key,
                Available = group.Sum(row => row.QuantityOnHand - row.QuantityReserved),
            })
            .ToDictionaryAsync(row => row.VariantId, row => row.Available, cancellationToken);

        return items
            .Where(item => variants.ContainsKey(item.ProductVariantId)
                           && products.ContainsKey(variants[item.ProductVariantId].ProductId))
            .Select(item => new WishlistRow(
                item,
                products[variants[item.ProductVariantId].ProductId],
                variants[item.ProductVariantId],
                prices.TryGetValue(item.ProductVariantId, out var price) ? price : null,
                stock.TryGetValue(item.ProductVariantId, out var available) ? available : 0))
            .ToArray();
    }

    public Task<WishlistItem?> FindAsync(Guid userId, Guid itemId, CancellationToken cancellationToken) =>
        db.WishlistItems.FirstOrDefaultAsync(item => item.Id == itemId && item.UserAccountId == userId,
            cancellationToken);

    public async Task<WishlistRow?> FindRowAsync(Guid userId, Guid itemId, CancellationToken cancellationToken)
    {
        var item = await db.WishlistItems.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == itemId && row.UserAccountId == userId, cancellationToken);

        if (item is null)
        {
            return null;
        }

        var variant = await db.ProductVariants.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == item.ProductVariantId, cancellationToken);

        if (variant is null)
        {
            return null;
        }

        var product = await db.Products.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == variant.ProductId, cancellationToken);

        if (product is null)
        {
            return null;
        }

        var price = await CheapestActivePriceAsync(variant.Id, cancellationToken);
        var available = await db.SellerOffers.AsNoTracking()
            .Where(offer => offer.ProductVariantId == variant.Id
                            && offer.Status == OfferStatus.Active
                            && offer.ArchivedAt == null)
            .Join(db.Inventories.AsNoTracking(), offer => offer.Id, inventory => inventory.SellerOfferId,
                (offer, inventory) => inventory.QuantityOnHand - inventory.QuantityReserved)
            .SumAsync(value => (int?)value, cancellationToken);

        return new WishlistRow(item, product, variant, price, available ?? 0);
    }

    public Task<WishlistItem?> FindByVariantAsync(
        Guid userId,
        Guid variantId,
        CancellationToken cancellationToken) =>
        db.WishlistItems.FirstOrDefaultAsync(
            item => item.UserAccountId == userId && item.ProductVariantId == variantId,
            cancellationToken);

    public Task<Product?> FindPublishedProductAsync(Guid productId, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking()
            .FirstOrDefaultAsync(product => product.Id == productId
                                            && product.Status == ProductStatus.Published
                                            && product.ArchivedAt == null,
                cancellationToken);

    public Task<ProductVariant?> FindVariantAsync(Guid variantId, CancellationToken cancellationToken) =>
        db.ProductVariants.AsNoTracking()
            .FirstOrDefaultAsync(variant => variant.Id == variantId
                                            && variant.Status == ProductVariantStatus.Active
                                            && variant.ArchivedAt == null,
                cancellationToken);

    public Task<ProductVariant?> FindDefaultVariantAsync(Guid productId, CancellationToken cancellationToken) =>
        db.ProductVariants.AsNoTracking()
            .Where(variant => variant.ProductId == productId
                              && variant.IsDefault
                              && variant.Status == ProductVariantStatus.Active
                              && variant.ArchivedAt == null)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<decimal?> CheapestActivePriceAsync(Guid variantId, CancellationToken cancellationToken) =>
        db.SellerOffers.AsNoTracking()
            .Where(offer => offer.ProductVariantId == variantId
                            && offer.Status == OfferStatus.Active
                            && offer.ArchivedAt == null)
            .MinAsync(offer => (decimal?)offer.Price, cancellationToken);

    public Task AddAsync(WishlistItem item, CancellationToken cancellationToken)
    {
        db.WishlistItems.Add(item);
        return Task.CompletedTask;
    }

    public void Remove(WishlistItem item) => db.WishlistItems.Remove(item);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
