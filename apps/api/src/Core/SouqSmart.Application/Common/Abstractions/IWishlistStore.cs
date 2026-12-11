using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>One saved line with the product summary and the live price and stock it needs.</summary>
public sealed record WishlistRow(
    WishlistItem Item,
    Product Product,
    ProductVariant Variant,
    decimal? CurrentPrice,
    int Available);

/// <summary>The wishlist port: owner-scoped reads and the one row per user+variant rule (INV-07).</summary>
public interface IWishlistStore
{
    /// <summary>Newest first; the caller fetches `limit + 1` rows to know whether another page exists.</summary>
    Task<IReadOnlyList<WishlistRow>> ListAsync(
        Guid userId,
        DateTimeOffset? beforeAt,
        Guid? beforeId,
        int limit,
        CancellationToken cancellationToken);

    Task<WishlistItem?> FindAsync(Guid userId, Guid itemId, CancellationToken cancellationToken);

    /// <summary>One hydrated row, used to answer a create or a repeat with the stored values.</summary>
    Task<WishlistRow?> FindRowAsync(Guid userId, Guid itemId, CancellationToken cancellationToken);

    Task<WishlistItem?> FindByVariantAsync(Guid userId, Guid variantId, CancellationToken cancellationToken);

    Task<Product?> FindPublishedProductAsync(Guid productId, CancellationToken cancellationToken);

    Task<ProductVariant?> FindVariantAsync(Guid variantId, CancellationToken cancellationToken);

    Task<ProductVariant?> FindDefaultVariantAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>The cheapest active offer price, or null when no offer exists yet.</summary>
    Task<decimal?> CheapestActivePriceAsync(Guid variantId, CancellationToken cancellationToken);

    Task AddAsync(WishlistItem item, CancellationToken cancellationToken);

    void Remove(WishlistItem item);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
