using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>
/// EF implementation of the offers port. Every vendor read is scoped by the company id the transport
/// validated, so a foreign row is never returned and the route can answer `404`.
/// </summary>
public sealed class OffersStore(SouqSmartDbContext db) : IOffersStore
{
    public async Task<(IReadOnlyList<OfferRow> Items, int TotalCount)> ListVendorOffersAsync(
        VendorOfferFilter filter,
        CancellationToken cancellationToken)
    {
        var query = Filtered(filter);

        var total = await query.CountAsync(cancellationToken);
        var offers = await Ordered(query, filter.Sort)
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return (await HydrateAsync(offers, cancellationToken), total);
    }

    public async Task<OfferRow?> FindVendorOfferAsync(
        Guid companyId,
        Guid offerId,
        CancellationToken cancellationToken)
    {
        var offer = await db.SellerOffers
            .FirstOrDefaultAsync(candidate => candidate.Id == offerId && candidate.CompanyId == companyId,
                cancellationToken);

        return offer is null ? null : (await HydrateAsync([offer], cancellationToken)).Single();
    }

    public Task<SellerOffer?> FindCompanyOfferForVariantAsync(
        Guid companyId,
        Guid variantId,
        CancellationToken cancellationToken) =>
        db.SellerOffers.FirstOrDefaultAsync(offer => offer.CompanyId == companyId
                                                     && offer.ProductVariantId == variantId
                                                     && offer.ArchivedAt == null,
            cancellationToken);

    public Task<bool> VariantBelongsToProductAsync(
        Guid productId,
        Guid variantId,
        CancellationToken cancellationToken) =>
        db.ProductVariants.AnyAsync(variant => variant.Id == variantId
                                               && variant.ProductId == productId
                                               && variant.ArchivedAt == null,
            cancellationToken);

    public Task<int> CountActiveReservationsAsync(Guid offerId, CancellationToken cancellationToken) =>
        db.InventoryReservations.CountAsync(reservation => reservation.SellerOfferId == offerId
                                                           && reservation.Status == ReservationStatus.Active,
            cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CountCompanyOffersAsync(
        Guid companyId,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        var counts = await db.SellerOffers.AsNoTracking()
            .Where(offer => offer.CompanyId == companyId
                            && offer.ArchivedAt == null
                            && productIds.Contains(offer.ProductId))
            .GroupBy(offer => offer.ProductId)
            .Select(group => new { ProductId = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        return counts.ToDictionary(row => row.ProductId, row => row.Count);
    }

    public Task<Company?> FindCompanyAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.Companies.FirstOrDefaultAsync(company => company.Id == companyId, cancellationToken);

    public async Task<Product?> FindProductWithVariantsAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await db.Products.FirstOrDefaultAsync(candidate => candidate.Id == productId, cancellationToken);

        return product;
    }

    public Task AddOfferAsync(SellerOffer offer, CancellationToken cancellationToken)
    {
        db.SellerOffers.Add(offer);
        return Task.CompletedTask;
    }

    public Task AddInventoryAsync(Inventory inventory, CancellationToken cancellationToken)
    {
        db.Inventories.Add(inventory);
        return Task.CompletedTask;
    }

    public Task AddTransactionAsync(InventoryTransaction transaction, CancellationToken cancellationToken)
    {
        db.InventoryTransactions.Add(transaction);
        return Task.CompletedTask;
    }

    public Task<StockAlert?> FindStockAlertAsync(
        Guid offerId,
        Guid? userId,
        string? email,
        CancellationToken cancellationToken)
    {
        var normalized = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

        return db.StockAlerts.FirstOrDefaultAsync(alert => alert.SellerOfferId == offerId
                                                           && alert.Status == StockAlertStatus.Active
                                                           && (userId == null || alert.UserAccountId == userId)
                                                           && (normalized == null || alert.Email == normalized),
            cancellationToken);
    }

    public Task AddStockAlertAsync(StockAlert alert, CancellationToken cancellationToken)
    {
        db.StockAlerts.Add(alert);
        return Task.CompletedTask;
    }

    public async Task<(IReadOnlyList<InventoryRow> Items, int TotalCount)> ListInventoryAsync(
        VendorInventoryFilter filter,
        CancellationToken cancellationToken)
    {
        var query = db.Inventories.AsNoTracking().Where(inventory => inventory.CompanyId == filter.CompanyId)
            .Join(db.SellerOffers, inventory => inventory.SellerOfferId, offer => offer.Id,
                (inventory, offer) => new { inventory, offer })
            .Join(db.ProductVariants, pair => pair.inventory.ProductVariantId, variant => variant.Id,
                (pair, variant) => new { pair.inventory, pair.offer, variant })
            .Join(db.Products, pair => pair.offer.ProductId, product => product.Id,
                (pair, product) => new { pair.inventory, pair.offer, pair.variant, product });

        if (filter.ProductId is { } productId)
        {
            query = query.Where(row => row.offer.ProductId == productId);
        }

        if (filter.VariantId is { } variantId)
        {
            query = query.Where(row => row.offer.ProductVariantId == variantId);
        }

        if (filter.LowStockOnly)
        {
            query = query.Where(row => row.inventory.QuantityOnHand - row.inventory.QuantityReserved
                                       <= row.inventory.LowStockThreshold);
        }

        if (filter.OutOfStockOnly)
        {
            query = query.Where(row => row.inventory.QuantityOnHand - row.inventory.QuantityReserved <= 0);
        }

        var total = await query.CountAsync(cancellationToken);

        query = filter.Sort switch
        {
            "available" => query.OrderBy(row => row.inventory.QuantityOnHand - row.inventory.QuantityReserved),
            "updatedAt" => query.OrderByDescending(row => row.inventory.UpdatedAt ?? row.inventory.CreatedAt),
            _ => query.OrderBy(row => row.variant.Sku),
        };

        var rows = await query
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return (rows
            .Select(row => new InventoryRow(row.inventory, row.offer, row.product, row.variant))
            .ToArray(), total);
    }

    public async Task<InventoryRow?> FindInventoryAsync(
        Guid companyId,
        Guid inventoryId,
        CancellationToken cancellationToken)
    {
        // No tracking on purpose: the stock writes are conditional SQL, which the change tracker
        // never sees. A tracked read here would hand the caller the quantity from before the
        // update (the stale-response defect), so this read always takes the database value.
        var inventory = await db.Inventories.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == inventoryId && candidate.CompanyId == companyId,
                cancellationToken);

        if (inventory is null)
        {
            return null;
        }

        var offer = await db.SellerOffers.SingleAsync(candidate => candidate.Id == inventory.SellerOfferId, cancellationToken);
        var variant = await db.ProductVariants.SingleAsync(candidate => candidate.Id == inventory.ProductVariantId, cancellationToken);
        var product = await db.Products.SingleAsync(candidate => candidate.Id == offer.ProductId, cancellationToken);

        return new InventoryRow(inventory, offer, product, variant);
    }

    public Task<Inventory?> FindInventoryByOfferAsync(Guid offerId, CancellationToken cancellationToken) =>
        db.Inventories.FirstOrDefaultAsync(inventory => inventory.SellerOfferId == offerId, cancellationToken);

    public Task<InventoryReservation?> FindReservationAsync(
        Guid reservationId,
        CancellationToken cancellationToken) =>
        db.InventoryReservations.FirstOrDefaultAsync(reservation => reservation.Id == reservationId, cancellationToken);

    public Task<InventoryReservation?> FindReservationByKeyAsync(
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        db.InventoryReservations.FirstOrDefaultAsync(reservation => reservation.IdempotencyKey == idempotencyKey,
            cancellationToken);

    public async Task<(IReadOnlyList<PublicOfferRow> Items, int TotalCount)> ListPublicOffersAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var query = db.SellerOffers.AsNoTracking()
            .Where(offer => offer.ProductId == productId
                            && offer.Status == OfferStatus.Active
                            && offer.ArchivedAt == null)
            .Join(db.Companies, offer => offer.CompanyId, company => company.Id, (offer, company) => new { offer, company })
            .Where(pair => pair.company.Status == CompanyStatus.Approved && !pair.company.SellingPaused)
            .Join(db.Inventories, pair => pair.offer.Id, inventory => inventory.SellerOfferId,
                (pair, inventory) => new { pair.offer, pair.company, inventory })
            .Join(db.ProductVariants, pair => pair.offer.ProductVariantId, variant => variant.Id,
                (pair, variant) => new { pair.offer, pair.company, pair.inventory, variant })
            .Where(row => row.variant.ArchivedAt == null && row.variant.Status == ProductVariantStatus.Active);

        var total = await query.CountAsync(cancellationToken);

        var rows = await query.OrderBy(row => row.offer.Price).ThenBy(row => row.offer.Id).ToListAsync(cancellationToken);

        return (rows
            .Select(row => new PublicOfferRow(row.offer, row.inventory, row.company, row.variant))
            .ToArray(), total);
    }

    public Task<Product?> FindPublishedProductAsync(Guid productId, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking()
            .FirstOrDefaultAsync(product => product.Id == productId && product.Status == ProductStatus.Published,
                cancellationToken);

    public async Task<PublicOfferRow?> FindPurchasableOfferAsync(Guid offerId, CancellationToken cancellationToken)
    {
        var row = await db.SellerOffers.AsNoTracking()
            .Where(offer => offer.Id == offerId
                            && offer.Status == OfferStatus.Active
                            && offer.ArchivedAt == null
                            && db.Products.Any(product => product.Id == offer.ProductId
                                                          && product.Status == ProductStatus.Published)
                            && db.ProductVariants.Any(variant => variant.Id == offer.ProductVariantId
                                                                 && variant.Status == ProductVariantStatus.Active
                                                                 && variant.ArchivedAt == null))
            .Join(db.Companies, offer => offer.CompanyId, company => company.Id, (offer, company) => new { offer, company })
            .Where(pair => pair.company.Status == CompanyStatus.Approved && !pair.company.SellingPaused)
            .Join(db.Inventories, pair => pair.offer.Id, inventory => inventory.SellerOfferId,
                (pair, inventory) => new { pair.offer, pair.company, inventory })
            .Join(db.ProductVariants, pair => pair.offer.ProductVariantId, variant => variant.Id,
                (pair, variant) => new { pair.offer, pair.company, pair.inventory, variant })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? null : new PublicOfferRow(row.offer, row.inventory, row.company, row.variant);
    }

    public void AddAudit(AuditLog entry) => db.AuditLogs.Add(entry);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    private IQueryable<SellerOffer> Filtered(VendorOfferFilter filter)
    {
        var query = db.SellerOffers.Where(offer => offer.CompanyId == filter.CompanyId);

        if (filter.Statuses.Count > 0)
        {
            var statuses = filter.Statuses.Select(value => Enum.Parse<OfferStatus>(value, true)).ToArray();
            query = query.Where(offer => statuses.Contains(offer.Status));
        }
        else
        {
            // The contract's default hides archived offers.
            query = query.Where(offer => offer.ArchivedAt == null);
        }

        if (filter.ProductId is { } productId)
        {
            query = query.Where(offer => offer.ProductId == productId);
        }

        if (filter.VariantId is { } variantId)
        {
            query = query.Where(offer => offer.ProductVariantId == variantId);
        }

        if (filter.LowStockOnly)
        {
            query = query.Where(offer => db.Inventories.Any(inventory =>
                inventory.SellerOfferId == offer.Id
                && inventory.QuantityOnHand - inventory.QuantityReserved <= inventory.LowStockThreshold));
        }

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim().ToLowerInvariant();
            query = query.Where(offer => db.ProductVariants.Any(variant =>
                variant.Id == offer.ProductVariantId
                && (variant.Sku.ToLower().Contains(term) || variant.NameEn.ToLower().Contains(term))));
        }

        return query;
    }

    private static IQueryable<SellerOffer> Ordered(IQueryable<SellerOffer> query, string sort) => sort switch
    {
        "price" => query.OrderBy(offer => offer.Price).ThenBy(offer => offer.Id),
        "sku" => query.OrderBy(offer => offer.ProductVariantId),
        "available" => query.OrderBy(offer => offer.Id),
        _ => query.OrderByDescending(offer => offer.UpdatedAt ?? offer.CreatedAt).ThenBy(offer => offer.Id),
    };

    private async Task<IReadOnlyList<OfferRow>> HydrateAsync(
        IReadOnlyList<SellerOffer> offers,
        CancellationToken cancellationToken)
    {
        if (offers.Count == 0)
        {
            return [];
        }

        var offerIds = offers.Select(offer => offer.Id).ToArray();
        var productIds = offers.Select(offer => offer.ProductId).Distinct().ToArray();
        var variantIds = offers.Select(offer => offer.ProductVariantId).Distinct().ToArray();
        var brandIds = await db.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id) && product.BrandId != null)
            .Select(product => product.BrandId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        var products = await db.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id, cancellationToken);
        var variants = await db.ProductVariants.AsNoTracking()
            .Where(variant => variantIds.Contains(variant.Id))
            .ToDictionaryAsync(variant => variant.Id, cancellationToken);
        var inventories = await db.Inventories
            .Where(inventory => offerIds.Contains(inventory.SellerOfferId))
            .ToDictionaryAsync(inventory => inventory.SellerOfferId, cancellationToken);
        var brands = await db.Brands.AsNoTracking()
            .Where(brand => brandIds.Contains(brand.Id))
            .ToDictionaryAsync(brand => brand.Id, cancellationToken);

        return offers.Select(offer =>
        {
            var product = products[offer.ProductId];
            var brandName = product.BrandId is { } brandId && brands.TryGetValue(brandId, out var brand)
                ? brand.NameEn
                : null;

            return new OfferRow(
                offer,
                product,
                variants[offer.ProductVariantId],
                inventories[offer.Id],
                brandName);
        }).ToArray();
    }
}
