using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Tests.S5;

/// <summary>
/// The snapshot host's offers port. It keeps the same rules as the EF store that the tests need:
/// every read is scoped by the company id, and an offer is only "purchasable" when the company is
/// approved and not paused. The atomic stock behaviour is proven on PostgreSQL, not here.
/// </summary>
public sealed class InMemoryOffersStore(SouqSmart.Tests.S3.InMemoryCatalogStore catalog) : IOffersStore
{
    public List<SellerOffer> Offers { get; } = [];

    public List<Inventory> Inventories { get; } = [];

    public List<InventoryTransaction> Transactions { get; } = [];

    public List<StockAlert> Alerts { get; } = [];

    public List<AuditLog> Audits { get; } = [];

    public List<InventoryReservation> Reservations { get; } = [];

    public Task<(IReadOnlyList<OfferRow> Items, int TotalCount)> ListVendorOffersAsync(
        VendorOfferFilter filter,
        CancellationToken cancellationToken)
    {
        var rows = Offers
            .Where(offer => offer.CompanyId == filter.CompanyId)
            .Where(offer => filter.Statuses.Count == 0
                ? offer.ArchivedAt is null
                : filter.Statuses.Contains(offer.Status.ToString(), StringComparer.OrdinalIgnoreCase))
            .Select(Hydrate)
            .OfType<OfferRow>()
            .ToArray();

        return Task.FromResult<(IReadOnlyList<OfferRow>, int)>((rows, rows.Length));
    }

    public Task<OfferRow?> FindVendorOfferAsync(
        Guid companyId,
        Guid offerId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Offers
            .Where(offer => offer.Id == offerId && offer.CompanyId == companyId)
            .Select(Hydrate)
            .OfType<OfferRow>()
            .FirstOrDefault());

    public Task<SellerOffer?> FindCompanyOfferForVariantAsync(
        Guid companyId,
        Guid variantId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Offers.FirstOrDefault(offer => offer.CompanyId == companyId
                                                       && offer.ProductVariantId == variantId
                                                       && offer.ArchivedAt is null));

    public Task<bool> VariantBelongsToProductAsync(
        Guid productId,
        Guid variantId,
        CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Variants.Any(variant => variant.Id == variantId
                                                        && variant.ProductId == productId
                                                        && variant.ArchivedAt is null));

    public Task<int> CountActiveReservationsAsync(Guid offerId, CancellationToken cancellationToken) =>
        Task.FromResult(Reservations.Count(reservation => reservation.SellerOfferId == offerId
                                                          && reservation.Status == ReservationStatus.Active));

    public Task<IReadOnlyDictionary<Guid, int>> CountCompanyOffersAsync(
        Guid companyId,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, int>>(Offers
            .Where(offer => offer.CompanyId == companyId
                            && offer.ArchivedAt is null
                            && productIds.Contains(offer.ProductId))
            .GroupBy(offer => offer.ProductId)
            .ToDictionary(group => group.Key, group => group.Count()));

    public Task<Company?> FindCompanyAsync(Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult<Company?>(null);

    public Task<Product?> FindProductWithVariantsAsync(Guid productId, CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Products.FirstOrDefault(product => product.Id == productId));

    public Task AddOfferAsync(SellerOffer offer, CancellationToken cancellationToken)
    {
        Offers.Add(offer);
        return Task.CompletedTask;
    }

    public Task AddInventoryAsync(Inventory inventory, CancellationToken cancellationToken)
    {
        Inventories.Add(inventory);
        return Task.CompletedTask;
    }

    public Task AddTransactionAsync(InventoryTransaction transaction, CancellationToken cancellationToken)
    {
        Transactions.Add(transaction);
        return Task.CompletedTask;
    }

    public Task<StockAlert?> FindStockAlertAsync(
        Guid offerId,
        Guid? userId,
        string? email,
        CancellationToken cancellationToken) =>
        Task.FromResult(Alerts.FirstOrDefault(alert => alert.SellerOfferId == offerId
                                                       && alert.Status == StockAlertStatus.Active
                                                       && (userId is null || alert.UserAccountId == userId)));

    public Task AddStockAlertAsync(StockAlert alert, CancellationToken cancellationToken)
    {
        Alerts.Add(alert);
        return Task.CompletedTask;
    }

    public Task<(IReadOnlyList<InventoryRow> Items, int TotalCount)> ListInventoryAsync(
        VendorInventoryFilter filter,
        CancellationToken cancellationToken)
    {
        var rows = Inventories
            .Where(inventory => inventory.CompanyId == filter.CompanyId)
            .Select(inventory =>
            {
                var offer = Offers.FirstOrDefault(candidate => candidate.Id == inventory.SellerOfferId);
                var variant = catalog.Variants.FirstOrDefault(candidate => candidate.Id == inventory.ProductVariantId);
                var product = offer is null
                    ? null
                    : catalog.Products.FirstOrDefault(candidate => candidate.Id == offer.ProductId);

                return offer is null || variant is null || product is null
                    ? null
                    : new InventoryRow(inventory, offer, product, variant);
            })
            .OfType<InventoryRow>()
            .ToArray();

        return Task.FromResult<(IReadOnlyList<InventoryRow>, int)>((rows, rows.Length));
    }

    public Task<InventoryRow?> FindInventoryAsync(
        Guid companyId,
        Guid inventoryId,
        CancellationToken cancellationToken) =>
        ListInventoryAsync(
            new VendorInventoryFilter(companyId, null, null, false, false, "sku", 1, 100),
            cancellationToken).ContinueWith(
            task => task.Result.Items.FirstOrDefault(row => row.Inventory.Id == inventoryId),
            cancellationToken);

    public Task<Inventory?> FindInventoryByOfferAsync(Guid offerId, CancellationToken cancellationToken) =>
        Task.FromResult(Inventories.FirstOrDefault(inventory => inventory.SellerOfferId == offerId));

    public Task<InventoryReservation?> FindReservationAsync(
        Guid reservationId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Reservations.FirstOrDefault(reservation => reservation.Id == reservationId));

    public Task<InventoryReservation?> FindReservationByKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        Task.FromResult(Reservations.FirstOrDefault(reservation => reservation.IdempotencyKey == idempotencyKey));

    public Task<(IReadOnlyList<PublicOfferRow> Items, int TotalCount)> ListPublicOffersAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var rows = Offers
            .Where(offer => offer.ProductId == productId
                            && offer.Status == OfferStatus.Active
                            && offer.ArchivedAt is null)
            .OrderBy(offer => offer.Price)
            .ThenBy(offer => offer.Id)
            .Select(offer =>
            {
                var variant = catalog.Variants.FirstOrDefault(candidate => candidate.Id == offer.ProductVariantId);
                var inventory = Inventories.FirstOrDefault(candidate => candidate.SellerOfferId == offer.Id);

                return variant is null || inventory is null
                    ? null
                    : new PublicOfferRow(offer, inventory, null!, variant);
            })
            .OfType<PublicOfferRow>()
            .ToArray();

        return Task.FromResult<(IReadOnlyList<PublicOfferRow>, int)>((rows, rows.Length));
    }

    public Task<Product?> FindPublishedProductAsync(Guid productId, CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Products.FirstOrDefault(product => product.Id == productId
                                                                  && product.Status == ProductStatus.Published));

    public Task<PublicOfferRow?> FindPurchasableOfferAsync(Guid offerId, CancellationToken cancellationToken) =>
        Task.FromResult<PublicOfferRow?>(null);

    public void AddAudit(AuditLog entry) => Audits.Add(entry);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private OfferRow? Hydrate(SellerOffer offer)
    {
        var variant = catalog.Variants.FirstOrDefault(candidate => candidate.Id == offer.ProductVariantId);
        var product = catalog.Products.FirstOrDefault(candidate => candidate.Id == offer.ProductId);
        var inventory = Inventories.FirstOrDefault(candidate => candidate.SellerOfferId == offer.Id);
        var brand = product?.BrandId is { } brandId
            ? catalog.Brands.FirstOrDefault(candidate => candidate.Id == brandId)
            : null;

        return variant is null || product is null || inventory is null
            ? null
            : new OfferRow(offer, product, variant, inventory, brand?.NameEn);
    }
}
