using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Catalog.Offers;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S5.Database;

/// <summary>
/// The response of a write route is the row the database now holds. The inventory adjust used to
/// answer with the quantity from before the conditional SQL update, because the handler re-read a
/// tracked entity the tracker had already cached; the smoke run found it. These tests drive the
/// real handler against real PostgreSQL and compare every response field with a fresh read.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class VendorWriteResponseTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task The_stock_adjustment_response_equals_the_database_and_writes_one_ledger_row()
    {
        var seed = await SeedAsync(quantity: 4);

        await using var db = fixture.CreateContext();
        var handler = await HandlerAsync(db, seed.CompanyId, seed.ActorId);

        var response = await handler.Handle(
            new UpdateVendorInventoryCommand(
                seed.InventoryId,
                SetQuantity: null,
                AdjustBy: 5,
                Reason: "received",
                Note: "smoke restock",
                LowStockThreshold: null,
                ExpectedVersion: null),
            default);

        response.QuantityOnHand.Should().Be(9, "4 + 5 is what the database committed");

        await using var check = fixture.CreateContext();
        var stored = await check.Inventories.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == seed.InventoryId);

        // The response is byte-for-byte the row: quantity, reserved, available and version.
        response.QuantityOnHand.Should().Be(stored.QuantityOnHand);
        response.QuantityReserved.Should().Be(stored.QuantityReserved);
        response.Available.Should().Be(stored.QuantityOnHand - stored.QuantityReserved);
        response.Version.Should().Be(stored.Version.ToString());

        var ledger = await check.InventoryTransactions
            .Where(entry => entry.InventoryId == seed.InventoryId)
            .ToListAsync();

        ledger.Should().HaveCount(2, "the opening stock row plus exactly one row for this change");
        ledger.Count(entry => entry.QuantityDelta == 5).Should().Be(1);
        ledger.Count(entry => entry.QuantityDelta == 4).Should().Be(1, "the opening stock row");
        ledger.Sum(entry => entry.QuantityDelta).Should().Be(stored.QuantityOnHand);
    }

    [Fact]
    public async Task The_stock_set_response_equals_the_database_after_a_return()
    {
        var seed = await SeedAsync(quantity: 8);

        await using var db = fixture.CreateContext();
        var handler = await HandlerAsync(db, seed.CompanyId, seed.ActorId);

        var response = await handler.Handle(
            new UpdateVendorInventoryCommand(
                seed.InventoryId,
                SetQuantity: 3,
                AdjustBy: null,
                Reason: "customerReturn",
                Note: null,
                LowStockThreshold: 1,
                ExpectedVersion: null),
            default);

        response.QuantityOnHand.Should().Be(3);
        response.LowStockThreshold.Should().Be(1);

        await using var check = fixture.CreateContext();
        var stored = await check.Inventories.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == seed.InventoryId);

        stored.QuantityOnHand.Should().Be(3);
        stored.LowStockThreshold.Should().Be(1);

        var ledger = await check.InventoryTransactions
            .Where(entry => entry.InventoryId == seed.InventoryId)
            .ToListAsync();

        ledger.Should().HaveCount(2);
        ledger.Single(entry => entry.QuantityDelta == -5).Type.Should().Be(InventoryTransactionType.Return);
        ledger.Sum(entry => entry.QuantityDelta).Should().Be(stored.QuantityOnHand);
    }

    private static async Task<UpdateVendorInventoryHandler> HandlerAsync(
        SouqSmartDbContext db,
        Guid companyId,
        Guid actorId)
    {
        var company = await db.Companies.AsNoTracking().SingleAsync(candidate => candidate.Id == companyId);

        var companies = Substitute.For<ICompanyStore>();
        companies.FindByIdAsync(companyId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Company?>(company));

        var accessor = Substitute.For<ICallerContextAccessor>();
        accessor.Caller.Returns(new CallerContext(
            actorId,
            Guid.NewGuid(),
            "Vendor",
            ["Vendor"],
            [],
            companyId,
            CompanyMembershipRole.Owner));

        return new UpdateVendorInventoryHandler(
            new OffersStore(db),
            new StockStore(db),
            companies,
            accessor,
            new FixedClock(Now));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed record Seed(Guid CompanyId, Guid InventoryId, Guid ActorId);

    /// <summary>An approved company, a published product and one offer with stock and its ledger row.</summary>
    private async Task<Seed> SeedAsync(int quantity)
    {
        await using var db = fixture.CreateContext();

        var companyType = CompanyType.Create(
            Guid.NewGuid(), $"seller-{Guid.NewGuid():N}"[..20], "بائع", "Seller");
        db.CompanyTypes.Add(companyType);

        var company = Company.CreateDraft(
            $"seller-{Guid.NewGuid():N}"[..24], "بائع", "Seller", "بائع", "Seller",
            companyType.Id, $"seller-{Guid.NewGuid():N}@example.com",
            $"+201{Random.Shared.Next(100000000, 999999999)}", null, null, Now);

        db.Companies.Add(company);

        // The ledger's actor column is a foreign key, so the caller must be a real user row.
        var actor = UserAccount.Register(
            $"owner-{Guid.NewGuid():N}@example.com", "hash", "Owner", "Smoke",
            AccountType.Individual, "en", Now);
        db.UserAccounts.Add(actor);

        var category = Category.Create(
            null, $"cat-{Guid.NewGuid():N}"[..20], "تصنيف", "Category", null, null, null, 0, Now);
        db.Categories.Add(category);

        var product = Product.Create(
            $"phone-{Guid.NewGuid():N}"[..24], "هاتف", "Phone", "short", "short", "full", "full",
            null, category.Id, company.Id, Now);

        product.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now);
        db.Products.Add(product);

        var variant = ProductVariant.Create(
            product.Id, $"SKU-{Guid.NewGuid():N}"[..16], "نسخة", "Variant", null,
            new Dictionary<string, string>(), null, null, null, null, true, Now);

        db.ProductVariants.Add(variant);
        await db.SaveChangesAsync();

        await db.Database.ExecuteSqlRawAsync(
            "UPDATE companies SET status = 'Approved' WHERE id = {0}", company.Id);

        var offer = SellerOffer.Create(
            product.Id, variant.Id, company.Id, 199.99m, null, 1, null, null, null, true, Now);
        db.SellerOffers.Add(offer);

        var inventory = Inventory.Create(offer.Id, company.Id, variant.Id, quantity, 2, Now);
        db.Inventories.Add(inventory);

        db.InventoryTransactions.Add(InventoryTransaction.ForHold(
            inventory.Id, offer.Id, InventoryTransactionType.StockIn, quantity, quantity, null, Now,
            "Opening stock"));

        await db.SaveChangesAsync();

        return new Seed(company.Id, inventory.Id, actor.Id);
    }
}
