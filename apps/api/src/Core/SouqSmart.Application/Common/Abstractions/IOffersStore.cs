using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>Offset paging and the closed filter set of `GET /vendor/offers`.</summary>
public sealed record VendorOfferFilter(
    Guid CompanyId,
    IReadOnlyCollection<string> Statuses,
    Guid? ProductId,
    Guid? VariantId,
    bool LowStockOnly,
    string? Query,
    string Sort,
    int PageIndex,
    int PageSize);

/// <summary>Offset paging and the closed filter set of `GET /vendor/inventory`.</summary>
public sealed record VendorInventoryFilter(
    Guid CompanyId,
    Guid? ProductId,
    Guid? VariantId,
    bool LowStockOnly,
    bool OutOfStockOnly,
    string Sort,
    int PageIndex,
    int PageSize);

/// <summary>An offer with the stock and the catalog rows a vendor row needs, loaded in one query.</summary>
public sealed record OfferRow(
    SellerOffer Offer,
    Product Product,
    ProductVariant Variant,
    Inventory Inventory,
    string? BrandNameEn);

public sealed record InventoryRow(Inventory Inventory, SellerOffer Offer, Product Product, ProductVariant Variant);

/// <summary>A public offer of a published product: price, stock and the selling company.</summary>
public sealed record PublicOfferRow(SellerOffer Offer, Inventory Inventory, Company Company, ProductVariant Variant);

/// <summary>
/// The offers and stock port. Stock is never read-modify-written in memory on a path that can race:
/// reservation, release, confirm and expiry are single conditional SQL statements inside a
/// transaction, so the database picks the winner.
/// </summary>
public interface IOffersStore
{
    Task<(IReadOnlyList<OfferRow> Items, int TotalCount)> ListVendorOffersAsync(
        VendorOfferFilter filter,
        CancellationToken cancellationToken);

    /// <summary>Null when the offer is not this company's row (the route answers `404`).</summary>
    Task<OfferRow?> FindVendorOfferAsync(Guid companyId, Guid offerId, CancellationToken cancellationToken);

    Task<SellerOffer?> FindCompanyOfferForVariantAsync(
        Guid companyId,
        Guid variantId,
        CancellationToken cancellationToken);

    Task<bool> VariantBelongsToProductAsync(Guid productId, Guid variantId, CancellationToken cancellationToken);

    /// <summary>Active holds on an offer; archiving needs them released (or `force`).</summary>
    Task<int> CountActiveReservationsAsync(Guid offerId, CancellationToken cancellationToken);

    /// <summary>This company's non-archived offers per product, for the vendor list's `offerCount`.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountCompanyOffersAsync(
        Guid companyId,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    Task<Company?> FindCompanyAsync(Guid companyId, CancellationToken cancellationToken);

    Task<Product?> FindProductWithVariantsAsync(Guid productId, CancellationToken cancellationToken);

    Task AddOfferAsync(SellerOffer offer, CancellationToken cancellationToken);

    Task AddInventoryAsync(Inventory inventory, CancellationToken cancellationToken);

    Task AddTransactionAsync(InventoryTransaction transaction, CancellationToken cancellationToken);

    Task<StockAlert?> FindStockAlertAsync(
        Guid offerId,
        Guid? userId,
        string? email,
        CancellationToken cancellationToken);

    Task AddStockAlertAsync(StockAlert alert, CancellationToken cancellationToken);

    Task<(IReadOnlyList<InventoryRow> Items, int TotalCount)> ListInventoryAsync(
        VendorInventoryFilter filter,
        CancellationToken cancellationToken);

    Task<InventoryRow?> FindInventoryAsync(Guid companyId, Guid inventoryId, CancellationToken cancellationToken);

    Task<Inventory?> FindInventoryByOfferAsync(Guid offerId, CancellationToken cancellationToken);

    Task<InventoryReservation?> FindReservationAsync(Guid reservationId, CancellationToken cancellationToken);

    Task<InventoryReservation?> FindReservationByKeyAsync(string idempotencyKey, CancellationToken cancellationToken);

    Task<(IReadOnlyList<PublicOfferRow> Items, int TotalCount)> ListPublicOffersAsync(
        Guid productId,
        CancellationToken cancellationToken);

    Task<Product?> FindPublishedProductAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>
    /// One offer a shopper may buy right now: published product, active variant, approved and
    /// unpaused company, active non-archived offer. Null in every other case.
    /// </summary>
    Task<PublicOfferRow?> FindPurchasableOfferAsync(Guid offerId, CancellationToken cancellationToken);

    void AddAudit(AuditLog entry);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
