using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S3;
using SouqSmart.Tests.S4;
using SouqSmart.Tests.S5;

namespace SouqSmart.Tests.S6;

/// <summary>A clock the tests control, projected as the .NET `TimeProvider` the handlers take.</summary>
public sealed class TestTimeProvider(IClock clock) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => clock.UtcNow;
}

/// <summary>
/// In-memory cart port with the same scoping and merge rule as the EF store: every lookup includes
/// the owner, and only one caller wins `Active → Converted`. The database constraints and the
/// parallel merge are proven on PostgreSQL, not here.
/// </summary>
public sealed class InMemoryCartStore(
    InMemoryCatalogStore catalog,
    InMemoryOffersStore offers,
    InMemoryCompanyStore companies) : ICartStore
{
    public List<Cart> Carts { get; } = [];

    public List<CartItem> Items { get; } = [];

    public List<Coupon> Coupons { get; } = [];

    public List<CouponUsage> Usages { get; } = [];

    private readonly object gate = new();

    public Task<Cart?> FindActiveUserCartAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Carts.FirstOrDefault(cart =>
            cart.UserAccountId == userId && cart.Status == CartStatus.Active));

    public Task<Cart?> FindActiveGuestCartAsync(string guestTokenHash, CancellationToken cancellationToken) =>
        Task.FromResult(Carts.FirstOrDefault(cart =>
            cart.GuestTokenHash == guestTokenHash && cart.Status == CartStatus.Active));

    public Task<Cart?> FindCartAsync(Guid cartId, CancellationToken cancellationToken) =>
        Task.FromResult(Carts.FirstOrDefault(cart => cart.Id == cartId));

    public Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CartItem>>(Items
            .Where(item => item.CartId == cartId)
            .OrderBy(item => item.AddedAt)
            .ThenBy(item => item.Id)
            .ToArray());

    public Task<CartItem?> FindItemAsync(Guid cartId, Guid itemId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.FirstOrDefault(item => item.Id == itemId && item.CartId == cartId));

    public Task<CartItem?> FindItemByOfferAsync(Guid cartId, Guid offerId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.FirstOrDefault(item => item.CartId == cartId && item.SellerOfferId == offerId));

    public Task<IReadOnlyList<CartOfferRow>> LoadOfferRowsAsync(
        IReadOnlyCollection<Guid> offerIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CartOfferRow>>(offers.Offers
            .Where(offer => offerIds.Contains(offer.Id))
            .Select(offer =>
            {
                var product = catalog.Products.FirstOrDefault(candidate => candidate.Id == offer.ProductId);
                var variant = catalog.Variants.FirstOrDefault(candidate => candidate.Id == offer.ProductVariantId);
                var company = companies.Companies.FirstOrDefault(candidate => candidate.Id == offer.CompanyId);
                var inventory = offers.Inventories.FirstOrDefault(candidate => candidate.SellerOfferId == offer.Id);

                return product is null || variant is null || company is null
                    ? null
                    : new CartOfferRow(offer, product, variant, company, inventory);
            })
            .OfType<CartOfferRow>()
            .ToArray());

    public Task<Coupon?> FindCouponByCodeAsync(string normalizedCode, CancellationToken cancellationToken) =>
        Task.FromResult(Coupons.FirstOrDefault(coupon => coupon.Code == normalizedCode));

    public Task<Coupon?> FindCouponAsync(Guid couponId, CancellationToken cancellationToken) =>
        Task.FromResult(Coupons.FirstOrDefault(coupon => coupon.Id == couponId));

    public Task<int> CountCouponUsagesAsync(Guid couponId, Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Usages.Count(usage => usage.CouponId == couponId && usage.UserAccountId == userId));

    public Task AddCartAsync(Cart cart, CancellationToken cancellationToken)
    {
        Carts.Add(cart);
        return Task.CompletedTask;
    }

    public Task AddItemAsync(CartItem item, CancellationToken cancellationToken)
    {
        Items.Add(item);
        return Task.CompletedTask;
    }

    public void RemoveItem(CartItem item) => Items.Remove(item);

    public Task<bool> TryMarkConvertedAsync(
        Guid cartId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        lock (gate)
        {
            var cart = Carts.FirstOrDefault(candidate =>
                candidate.Id == cartId && candidate.Status == CartStatus.Active);

            if (cart is null)
            {
                return Task.FromResult(false);
            }

            cart.MarkConverted(now);
            return Task.FromResult(true);
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>In-memory wishlist port with the owner-scoped reads the handlers rely on.</summary>
public sealed class InMemoryWishlistStore(
    InMemoryCatalogStore catalog,
    InMemoryOffersStore offers) : IWishlistStore
{
    public List<WishlistItem> Items { get; } = [];

    public async Task<IReadOnlyList<WishlistRow>> ListAsync(
        Guid userId,
        DateTimeOffset? beforeAt,
        Guid? beforeId,
        int limit,
        CancellationToken cancellationToken)
    {
        var rows = Items
            .Where(item => item.UserAccountId == userId)
            .Where(item => beforeAt is null
                           || item.CreatedAt < beforeAt
                           || (item.CreatedAt == beforeAt && beforeId is { } id && item.Id.CompareTo(id) < 0))
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .Take(limit)
            .Select(item => Row(item))
            .OfType<WishlistRow>()
            .ToArray();

        await Task.CompletedTask;
        return rows;
    }

    public Task<WishlistItem?> FindAsync(Guid userId, Guid itemId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.FirstOrDefault(item => item.Id == itemId && item.UserAccountId == userId));

    public Task<WishlistRow?> FindRowAsync(Guid userId, Guid itemId, CancellationToken cancellationToken) =>
        Task.FromResult(Items
            .Where(item => item.Id == itemId && item.UserAccountId == userId)
            .Select(Row)
            .FirstOrDefault());

    public Task<WishlistItem?> FindByVariantAsync(
        Guid userId,
        Guid variantId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Items.FirstOrDefault(item =>
            item.UserAccountId == userId && item.ProductVariantId == variantId));

    public Task<Product?> FindPublishedProductAsync(Guid productId, CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Products.FirstOrDefault(product =>
            product.Id == productId
            && product.Status == ProductStatus.Published
            && product.ArchivedAt is null));

    public Task<ProductVariant?> FindVariantAsync(Guid variantId, CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Variants.FirstOrDefault(variant =>
            variant.Id == variantId
            && variant.Status == ProductVariantStatus.Active
            && variant.ArchivedAt is null));

    public Task<ProductVariant?> FindDefaultVariantAsync(Guid productId, CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Variants.FirstOrDefault(variant =>
            variant.ProductId == productId
            && variant.IsDefault
            && variant.Status == ProductVariantStatus.Active
            && variant.ArchivedAt is null));

    public Task<decimal?> CheapestActivePriceAsync(Guid variantId, CancellationToken cancellationToken) =>
        Task.FromResult(offers.Offers
            .Where(offer => offer.ProductVariantId == variantId
                            && offer.Status == OfferStatus.Active
                            && offer.ArchivedAt is null)
            .Select(offer => (decimal?)offer.Price)
            .Min());

    public Task AddAsync(WishlistItem item, CancellationToken cancellationToken)
    {
        Items.Add(item);
        return Task.CompletedTask;
    }

    public void Remove(WishlistItem item) => Items.Remove(item);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private WishlistRow? Row(WishlistItem item)
    {
        var variant = catalog.Variants.FirstOrDefault(candidate => candidate.Id == item.ProductVariantId);
        var product = variant is null
            ? null
            : catalog.Products.FirstOrDefault(candidate => candidate.Id == variant.ProductId);

        if (variant is null || product is null)
        {
            return null;
        }

        var price = offers.Offers
            .Where(offer => offer.ProductVariantId == variant.Id
                            && offer.Status == OfferStatus.Active
                            && offer.ArchivedAt is null)
            .Select(offer => (decimal?)offer.Price)
            .Min();

        var available = offers.Offers
            .Where(offer => offer.ProductVariantId == variant.Id
                            && offer.Status == OfferStatus.Active
                            && offer.ArchivedAt is null)
            .Select(offer => offers.Inventories.FirstOrDefault(inventory => inventory.SellerOfferId == offer.Id))
            .Where(inventory => inventory is not null)
            .Sum(inventory => inventory!.QuantityOnHand - inventory.QuantityReserved);

        return new WishlistRow(item, product, variant, price, available);
    }
}

/// <summary>The S4 host plus the S6 ports, with generous limits unless a test lowers them.</summary>
public class S6TestHost : S4TestHost
{
    public InMemoryCartStore Shopping { get; }

    public InMemoryWishlistStore Wishlist { get; }

    public S6TestHost()
    {
        // S3TestHost owns the offers port (and feeds the catalog from it).
        Shopping = new InMemoryCartStore(Catalog, Offers, Companies);
        Wishlist = new InMemoryWishlistStore(Catalog, Offers);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimits:CartWrite:Burst"] = "100000",
                ["RateLimits:CouponApply:Burst"] = "100000",
            }));

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IOffersStore>(Offers);
            services.AddSingleton<ICartStore>(Shopping);
            services.AddSingleton<IWishlistStore>(Wishlist);
            services.AddSingleton<TimeProvider>(new TestTimeProvider(Clock));
        });
    }

    /// <summary>A published product of the company with one active offer and stock.</summary>
    public (Product Product, ProductVariant Variant, SellerOffer Offer) SeedOffer(
        Guid companyId,
        decimal price,
        int stock,
        string nameEn = "Cart phone",
        string sku = "CART-1")
    {
        var category = SeedCategory($"cart-{Guid.NewGuid():N}"[..30], "Cart category");
        var product = SeedCompanyProduct(companyId, category.Id, nameEn, sku);
        var variant = Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var offer = SellerOffer.Create(
            product.Id,
            variant.Id,
            companyId,
            price,
            null,
            1,
            null,
            null,
            null,
            publish: true,
            Clock.UtcNow);

        Offers.Offers.Add(offer);
        Offers.Inventories.Add(Inventory.Create(offer.Id, companyId, variant.Id, stock, 2, Clock.UtcNow));

        return (product, variant, offer);
    }

    public Coupon SeedCoupon(
        string code,
        decimal percentage,
        decimal? maxDiscount = null,
        decimal minOrder = 0m,
        int? maxRedemptions = null)
    {
        var coupon = Coupon.Create(
            code,
            CouponDiscountType.Percentage,
            percentage,
            maxDiscount,
            minOrder,
            maxRedemptions,
            null,
            null,
            Clock.UtcNow);

        Shopping.Coupons.Add(coupon);
        return coupon;
    }

    /// <summary>A signed-in buyer with no company context.</summary>
    public Task<(HttpClient Client, string Csrf)> CustomerAsync(string email) =>
        CompanyTestSupport.SignInAsync(this, email);
}
