using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S5.Database;

/// <summary>
/// The catalog price wiring on a real PostgreSQL: the card price comes from active offers of
/// approved, unpaused companies, and `price_asc`/`price_desc` order on the cheapest offer with an
/// id tie-break. A paused company's cheaper offer must not win.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class CatalogPriceTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Price_sorts_use_the_cheapest_active_offer_and_ignore_a_paused_company()
    {
        var (cheap, expensive, paused, categoryId) = await SeedAsync();

        await using var db = fixture.CreateContext();
        var store = new CatalogStore(db);

        var ascending = await store.ListProductsAsync(
            Query("price_asc", categoryId), default);

        ascending.Items.Select(row => row.Product.Id).Should().Equal(cheap, expensive);
        ascending.Items[0].Offers!.PriceFrom.Should().Be(90m, "the paused company's 50 is not purchasable");
        ascending.Items[1].Offers!.PriceFrom.Should().Be(120m);

        var descending = await store.ListProductsAsync(Query("price_desc", categoryId), default);

        descending.Items.Select(row => row.Product.Id).Should().Equal(expensive, cheap);
        paused.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task A_product_without_stock_is_listed_but_not_in_stock()
    {
        var (cheap, _, _, categoryId) = await SeedAsync();

        await using var db = fixture.CreateContext();
        var store = new CatalogStore(db);

        var page = await store.ListProductsAsync(Query("price_asc", categoryId), default);
        var row = page.Items.Single(item => item.Product.Id == cheap);

        row.Offers.Should().NotBeNull();
        row.Offers!.InStock.Should().BeFalse("the hold leaves zero free units");
        row.Offers.SellerCount.Should().Be(1);
    }

    private static CatalogQuery Query(string sort, Guid categoryId) =>
        new(null, [categoryId], [], null, [], sort, null, 10);

    /// <summary>
    /// Two published products. The cheaper product's only stock is fully held, and a paused company
    /// offers the second product at 50 — which must never be the price a shopper sees.
    /// </summary>
    private async Task<(Guid Cheap, Guid Expensive, Guid Paused, Guid Category)> SeedAsync()
    {
        await using var db = fixture.CreateContext();

        var vendor = await SeedCompanyAsync(db, paused: false);
        var pausedVendor = await SeedCompanyAsync(db, paused: true);

        var category = Category.Create(
            null, $"cat-{Guid.NewGuid():N}"[..20], "تصنيف", "Category", null, null, null, 0, Now);
        db.Categories.Add(category);

        var cheap = await SeedProductAsync(db, category.Id, vendor, -1, 90m, Stock(5, 0));
        var expensive = await SeedProductAsync(db, category.Id, vendor, -2, 120m, Stock(3, 0));

        await db.SaveChangesAsync();

        // The hold on the cheap product leaves it out of stock, at the data level.
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE inventories SET quantity_reserved = 5 WHERE seller_offer_id IN (SELECT id FROM seller_offers WHERE product_id = {0})",
            cheap);

        if (pausedVendor is not null)
        {
            var variant = await db.ProductVariants.FirstAsync(row => row.ProductId == expensive);
            await AddOfferAsync(db, expensive, variant.Id, pausedVendor.Value, 50m, Stock(9, 0));
            await db.SaveChangesAsync();
        }

        return (cheap, expensive, pausedVendor ?? Guid.Empty, category.Id);
    }

    private static (int OnHand, int Reserved) Stock(int onHand, int reserved) => (onHand, reserved);

    private static async Task<Guid> SeedProductAsync(
        SouqSmartDbContext db,
        Guid categoryId,
        Guid? companyId,
        int suffix,
        decimal price,
        (int OnHand, int Reserved) stock)
    {
        var product = Product.Create(
            $"phone-{Math.Abs(suffix)}-{Guid.NewGuid():N}"[..24],
            "هاتف", $"Phone {suffix}", "short", "short", "full", "full",
            null, categoryId, companyId, Now);

        product.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now);
        db.Products.Add(product);

        var variant = ProductVariant.Create(
            product.Id, $"SKU-{Guid.NewGuid():N}"[..16], "نسخة", "Variant", null,
            new Dictionary<string, string>(), null, null, null, null, true, Now);

        db.ProductVariants.Add(variant);

        if (companyId is { } seller)
        {
            await AddOfferAsync(db, product.Id, variant.Id, seller, price, stock);
        }

        return product.Id;
    }

    private static async Task AddOfferAsync(
        SouqSmartDbContext db,
        Guid productId,
        Guid variantId,
        Guid companyId,
        decimal price,
        (int OnHand, int Reserved) stock)
    {
        var offer = SellerOffer.Create(
            productId, variantId, companyId, price, null, 1, null, null, null, true, Now);

        db.SellerOffers.Add(offer);

        var inventory = Inventory.Create(offer.Id, companyId, variantId, stock.OnHand, 1, Now);
        db.Inventories.Add(inventory);


    }

    private static async Task<Guid?> SeedCompanyAsync(SouqSmartDbContext db, bool paused)
    {
        var type = CompanyType.Create(Guid.NewGuid(), $"t-{Guid.NewGuid():N}"[..20], "بائع", "Seller");
        db.CompanyTypes.Add(type);

        var company = Company.CreateDraft(
            $"seller-{Guid.NewGuid():N}"[..24], "بائع", "Seller", "بائع", "Seller", type.Id,
            $"seller-{Guid.NewGuid():N}@example.com",
            $"+201{Random.Shared.Next(100000000, 999999999)}", null, null, Now);

        db.Companies.Add(company);
        await db.SaveChangesAsync();

        await db.Database.ExecuteSqlRawAsync(
            "UPDATE companies SET status = 'Approved', selling_paused = {0} WHERE id = {1}", paused, company.Id);

        return company.Id;
    }
}
