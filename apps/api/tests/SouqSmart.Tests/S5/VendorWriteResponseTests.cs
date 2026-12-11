using System.Net;
using SouqSmart.Application.Features.Catalog.Governance;
using SouqSmart.Application.Features.Catalog.Offers;
using SouqSmart.Domain.Enums;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S5;

/// <summary>
/// Every S5 write route answers with the row the store now holds. The inventory adjust failed this
/// in the smoke run (it answered with the quantity from before the atomic update); the real
/// PostgreSQL test <c>VendorWriteResponseTests</c> proves the fix at the store level. These tests
/// keep the same "response equals stored row" rule for the other write routes, so the pattern
/// cannot come back unnoticed.
/// </summary>
public sealed class VendorWriteResponseTests : IClassFixture<S4TestHost>
{
    private readonly S4TestHost _host;

    public VendorWriteResponseTests(S4TestHost host) => _host = host;

    [Fact]
    public async Task An_offer_create_response_equals_the_stored_offer_inventory_and_ledger()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "response.create@example.com");

        var category = _host.SeedCategory($"resp-create-{Guid.NewGuid():N}"[..30], "Response create");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Response phone", "RESPC");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var created = await S4TestSupport.PostAsync(
            client,
            $"/api/v1/vendor/products/{product.Id}/offers",
            OfferBody(variant.Id, price: 100m, initialQuantity: 5),
            csrf);

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var response = await S4TestSupport.ReadAsync<VendorOfferDto>(created);

        var stored = _host.Offers.Offers.Single(offer => offer.Id == response.Id);
        var inventory = _host.Offers.Inventories.Single(row => row.SellerOfferId == response.Id);

        response.Price.Amount.Should().Be(stored.Price);
        response.Status.Should().Be(stored.Status.ToString());
        response.AvailableQuantity.Should().Be(inventory.QuantityOnHand - inventory.QuantityReserved);
        inventory.QuantityOnHand.Should().Be(5);

        var ledger = _host.Offers.Transactions.Where(entry => entry.InventoryId == inventory.Id).ToArray();
        ledger.Should().ContainSingle(entry => entry.QuantityDelta == 5);
    }

    [Fact]
    public async Task An_offer_update_response_equals_the_stored_offer()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "response.update@example.com");

        var category = _host.SeedCategory($"resp-update-{Guid.NewGuid():N}"[..30], "Response update");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Update phone", "RESPU");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var created = await S4TestSupport.PostAsync(
            client,
            $"/api/v1/vendor/products/{product.Id}/offers",
            OfferBody(variant.Id, price: 100m, initialQuantity: 5),
            csrf);
        var offer = await S4TestSupport.ReadAsync<VendorOfferDto>(created);

        var updated = await CompanyTestSupport.PatchAsync(
            client,
            $"/api/v1/vendor/offers/{offer.Id}",
            new { price = 77.5m, status = "Inactive", lowStockThreshold = 3 },
            csrf);

        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        var response = await S4TestSupport.ReadAsync<VendorOfferDto>(updated);
        var stored = _host.Offers.Offers.Single(row => row.Id == offer.Id);
        var inventory = _host.Offers.Inventories.Single(row => row.SellerOfferId == offer.Id);

        response.Price.Amount.Should().Be(stored.Price).And.Be(77.5m);
        response.Status.Should().Be(stored.Status.ToString()).And.Be(OfferStatus.Inactive.ToString());
        inventory.LowStockThreshold.Should().Be(3);
    }

    [Fact]
    public async Task An_archive_response_equals_the_stored_offer()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "response.archive@example.com");

        var category = _host.SeedCategory($"resp-archive-{Guid.NewGuid():N}"[..30], "Response archive");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Archive phone", "RESPA");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var created = await S4TestSupport.PostAsync(
            client,
            $"/api/v1/vendor/products/{product.Id}/offers",
            OfferBody(variant.Id, price: 100m, initialQuantity: 5),
            csrf);
        var offer = await S4TestSupport.ReadAsync<VendorOfferDto>(created);

        var archived = await S4TestSupport.PostAsync(
            client, $"/api/v1/vendor/offers/{offer.Id}/archive", new { }, csrf);

        archived.StatusCode.Should().Be(HttpStatusCode.OK);
        var response = await S4TestSupport.ReadAsync<ArchiveOfferResult>(archived);
        var stored = _host.Offers.Offers.Single(row => row.Id == offer.Id);

        response.Status.Should().Be(stored.Status.ToString()).And.Be(OfferStatus.Archived.ToString());
        stored.ArchivedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task A_stock_adjust_response_equals_the_stored_inventory_and_the_ledger()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "response.stock@example.com");

        var category = _host.SeedCategory($"resp-stock-{Guid.NewGuid():N}"[..30], "Response stock");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Stock phone", "RESPS");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var created = await S4TestSupport.PostAsync(
            client,
            $"/api/v1/vendor/products/{product.Id}/offers",
            OfferBody(variant.Id, price: 100m, initialQuantity: 4),
            csrf);
        var offer = await S4TestSupport.ReadAsync<VendorOfferDto>(created);
        var inventory = _host.Offers.Inventories.Single(row => row.SellerOfferId == offer.Id);

        var adjusted = await CompanyTestSupport.PatchAsync(
            client,
            $"/api/v1/vendor/inventory/{inventory.Id}",
            new { adjustBy = 5, reason = "received" },
            csrf);

        adjusted.StatusCode.Should().Be(HttpStatusCode.OK);
        var response = await S4TestSupport.ReadAsync<InventoryRowDto>(adjusted);

        response.QuantityOnHand.Should().Be(inventory.QuantityOnHand).And.Be(9);
        response.QuantityReserved.Should().Be(inventory.QuantityReserved);
        response.Available.Should().Be(inventory.QuantityOnHand - inventory.QuantityReserved);

        var ledger = _host.Offers.Transactions.Where(entry => entry.InventoryId == inventory.Id).ToArray();
        ledger.Should().HaveCount(2, "opening stock plus exactly one row for this adjustment");
        ledger.Count(entry => entry.QuantityDelta == 5).Should().Be(1);
        ledger.Count(entry => entry.QuantityDelta == 4).Should().Be(1, "the opening stock row");
    }

    [Fact]
    public async Task A_product_create_response_matches_the_offer_and_stock_it_stored()
    {
        var (client, csrf, company, ownerId) = await S4TestSupport.VendorAsync(_host, "response.product@example.com");

        var category = _host.SeedCategory($"resp-product-{Guid.NewGuid():N}"[..30], "Response product");
        var media = _host.SeedOwnedFile(ownerId, "ProductImage");

        var created = await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products",
            new
            {
                nameAr = "منتج استجابة",
                nameEn = $"Response product {Guid.NewGuid():N}"[..40],
                shortDescriptionAr = "وصف قصير",
                shortDescriptionEn = "Short description",
                descriptionAr = "وصف كامل",
                descriptionEn = "Full description",
                categoryId = category.Id,
                variants = new[]
                {
                    new
                    {
                        sku = $"RESPP-{Guid.NewGuid():N}"[..24],
                        nameAr = "افتراضي",
                        nameEn = "Default",
                        isDefault = true,
                        attributes = new Dictionary<string, string>(),
                        price = 120m,
                        minOrderQuantity = 1,
                        initialQuantity = 5,
                    },
                },
                media = new[]
                {
                    new { fileAssetId = media.Id, altAr = "صورة", altEn = "Image", isPrimary = true },
                },
                submitForReview = false,
            },
            csrf);

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var response = await S4TestSupport.ReadAsync<VendorProductDto>(created);

        response.OfferCount.Should().Be(1);

        var offer = _host.Offers.Offers.Single(row => row.ProductId == response.Id);
        var inventory = _host.Offers.Inventories.Single(row => row.SellerOfferId == offer.Id);

        offer.CompanyId.Should().Be(company.Id);
        inventory.QuantityOnHand.Should().Be(5);
        _host.Offers.Transactions
            .Where(entry => entry.InventoryId == inventory.Id)
            .Should().ContainSingle(entry => entry.QuantityDelta == 5);
    }

    private static object OfferBody(Guid variantId, decimal price, int initialQuantity) => new
    {
        variantId,
        price,
        compareAtPrice = (decimal?)null,
        minOrderQuantity = 1,
        maxOrderQuantity = (int?)null,
        initialQuantity,
        lowStockThreshold = 2,
        deliveryEstimateDays = (object?)null,
        publish = true,
    };
}
