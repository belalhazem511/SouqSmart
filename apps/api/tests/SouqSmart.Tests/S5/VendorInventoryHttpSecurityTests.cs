using System.Net;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Offers;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S5;

/// <summary>
/// The vendor stock routes over HTTP. Every row is scoped by the session company, a foreign row is
/// 404 like a missing one, a paused or unapproved company cannot write, and a correction that would
/// fall below the reserved quantity is refused without a ledger row.
/// </summary>
public sealed class VendorInventoryHttpSecurityTests : IClassFixture<S4TestHost>
{
    private const string Inventory = "/api/v1/vendor/inventory";

    private readonly S4TestHost _host;

    public VendorInventoryHttpSecurityTests(S4TestHost host) => _host = host;

    [Fact]
    public async Task A_foreign_inventory_row_is_not_listed_and_patch_is_404_like_a_missing_row()
    {
        var (clientA, csrfA, _, _) = await S4TestSupport.VendorAsync(_host, "inventory.a@example.com");
        var (clientB, csrfB, companyB, _) = await S4TestSupport.VendorAsync(_host, "inventory.b@example.com");

        var category = _host.SeedCategory($"inventory-{Guid.NewGuid():N}"[..30], "Inventory");
        var product = _host.SeedCompanyProduct(companyB.Id, category.Id, "Stocked phone", "STOCK");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var created = await S4TestSupport.PostAsync(
            clientB, $"/api/v1/vendor/products/{product.Id}/offers", OfferBody(variant.Id), csrfB);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var offer = await S4TestSupport.ReadAsync<VendorOfferDto>(created);
        var inventoryId = _host.Offers.Inventories.Single(row => row.SellerOfferId == offer.Id).Id;

        var listA = await S4TestSupport.ReadAsync<PaginatedResponse<InventoryRowDto>>(
            await clientA.GetAsync($"{Inventory}?pageSize=100"));
        listA.Data.Should().NotContain(row => row.Id == inventoryId);

        var foreign = await CompanyTestSupport.PatchAsync(
            clientA, $"{Inventory}/{inventoryId}", new { adjustBy = 1, reason = "received" }, csrfA);
        var missing = await CompanyTestSupport.PatchAsync(
            clientA, $"{Inventory}/{Guid.NewGuid()}", new { adjustBy = 1, reason = "received" }, csrfA);

        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await S4TestSupport.ErrorOf(foreign)).Should().BeEquivalentTo(await S4TestSupport.ErrorOf(missing));

        var listB = await S4TestSupport.ReadAsync<PaginatedResponse<InventoryRowDto>>(
            await clientB.GetAsync($"{Inventory}?pageSize=100"));
        listB.Data.Should().Contain(row => row.Id == inventoryId);
    }

    [Fact]
    public async Task An_unapproved_company_can_read_but_cannot_write_stock()
    {
        var (client, csrf, _, _) = await S4TestSupport.VendorAsync(
            _host, "inventory.pending@example.com", approved: false);

        (await client.GetAsync(Inventory)).StatusCode.Should().Be(HttpStatusCode.OK);

        var response = await CompanyTestSupport.PatchAsync(
            client,
            $"{Inventory}/{Guid.NewGuid()}",
            new { adjustBy = 1, reason = "received" },
            csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.CompanyNotActive);
    }

    [Fact]
    public async Task A_paused_company_can_read_but_cannot_write_stock()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "inventory.paused@example.com");

        var category = _host.SeedCategory($"inventory-paused-{Guid.NewGuid():N}"[..30], "Inventory paused");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Paused stock", "PSTOCK");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var created = await S4TestSupport.PostAsync(
            client, $"/api/v1/vendor/products/{product.Id}/offers", OfferBody(variant.Id), csrf);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var offer = await S4TestSupport.ReadAsync<VendorOfferDto>(created);
        var inventoryId = _host.Offers.Inventories.Single(row => row.SellerOfferId == offer.Id).Id;

        (await CompanyTestSupport.PatchAsync(
            client, "/api/v1/vendor/selling-status", new { sellingPaused = true }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await client.GetAsync(Inventory)).StatusCode.Should().Be(HttpStatusCode.OK);

        var response = await CompanyTestSupport.PatchAsync(
            client, $"{Inventory}/{inventoryId}", new { adjustBy = 1, reason = "received" }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.SellingPaused);
    }

    [Fact]
    public async Task A_correction_below_the_reserved_quantity_is_refused_without_a_ledger_row()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "inventory.reserved@example.com");

        var category = _host.SeedCategory($"inventory-res-{Guid.NewGuid():N}"[..30], "Inventory reserved");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Reserved stock", "RSTOCK");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var created = await S4TestSupport.PostAsync(
            client, $"/api/v1/vendor/products/{product.Id}/offers", OfferBody(variant.Id), csrf);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var offer = await S4TestSupport.ReadAsync<VendorOfferDto>(created);

        var inventory = _host.Offers.Inventories.Single(row => row.SellerOfferId == offer.Id);
        inventory.ApplyReservation(3, _host.Now);
        var ledgerBefore = _host.Offers.Transactions.Count(entry => entry.InventoryId == inventory.Id);

        var response = await CompanyTestSupport.PatchAsync(
            client,
            $"{Inventory}/{inventory.Id}",
            new { setQuantity = 2, reason = "correction" },
            csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.StockCorrectionBelowReserved);
        _host.Offers.Transactions.Count(entry => entry.InventoryId == inventory.Id).Should().Be(ledgerBefore);
        inventory.QuantityOnHand.Should().Be(5);
        inventory.QuantityReserved.Should().Be(3);
    }

    [Fact]
    public async Task A_successful_adjustment_writes_exactly_one_ledger_row()
    {
        var (client, csrf, company, _) = await S4TestSupport.VendorAsync(_host, "inventory.adjust@example.com");

        var category = _host.SeedCategory($"inventory-adj-{Guid.NewGuid():N}"[..30], "Inventory adjust");
        var product = _host.SeedCompanyProduct(company.Id, category.Id, "Adjusted stock", "ASTOCK");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);

        var created = await S4TestSupport.PostAsync(
            client, $"/api/v1/vendor/products/{product.Id}/offers", OfferBody(variant.Id, initialQuantity: 2), csrf);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var offer = await S4TestSupport.ReadAsync<VendorOfferDto>(created);

        var inventory = _host.Offers.Inventories.Single(row => row.SellerOfferId == offer.Id);
        _host.Offers.Transactions.Count(entry => entry.InventoryId == inventory.Id).Should().Be(1);

        var response = await CompanyTestSupport.PatchAsync(
            client,
            $"{Inventory}/{inventory.Id}",
            new { adjustBy = 3, reason = "received" },
            csrf);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var row = await S4TestSupport.ReadAsync<InventoryRowDto>(response);

        row.QuantityOnHand.Should().Be(5);
        row.QuantityReserved.Should().Be(0);
        row.Available.Should().Be(5);
        _host.Offers.Transactions.Count(entry => entry.InventoryId == inventory.Id).Should().Be(2);
        _host.Offers.Transactions
            .Where(entry => entry.InventoryId == inventory.Id)
            .Should().ContainSingle(entry => entry.QuantityDelta == 3);
    }

    private static object OfferBody(Guid variantId, int initialQuantity = 5) => new
    {
        variantId,
        price = 100m,
        compareAtPrice = (decimal?)null,
        minOrderQuantity = 1,
        maxOrderQuantity = (int?)null,
        initialQuantity,
        lowStockThreshold = 2,
        deliveryEstimateDays = (object?)null,
        publish = true,
    };
}
