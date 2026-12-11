using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S5.Database;

/// <summary>
/// The stock guarantees, proved on a real PostgreSQL: the race (RACE-01), the expiry boundary
/// (RACE-02), the idempotent retry (A-8), the append-only ledger, and the tenant scope of the
/// offer store.
///
/// Each test fails when its protection is removed: the conditional `WHERE` in the store, the
/// `status = 'Active'` predicate on release, the `status = 'Active' AND expires_at > now()`
/// claim on confirm, the idempotency lookup, or the ledger trigger.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class StockStoreTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Fifty_concurrent_reservations_on_ten_units_succeed_exactly_ten_times()
    {
        var seed = await SeedAsync(quantity: 10);

        var outcomes = await Task.WhenAll(Enumerable.Range(0, 50).Select(async _ =>
        {
            await using var db = fixture.CreateContext();

            return await new StockStore(db).CreateReservationAsync(
                seed.OfferId, seed.InventoryId, 1, TimeSpan.FromMinutes(15), null, Now, default);
        }));

        outcomes.Count(reservation => reservation is not null).Should().Be(10);
        outcomes.Count(reservation => reservation is null).Should().Be(40);

        await using var check = fixture.CreateContext();
        var inventory = await check.Inventories.SingleAsync(candidate => candidate.Id == seed.InventoryId);

        inventory.QuantityOnHand.Should().Be(10, "a hold never changes the on-hand count");
        inventory.QuantityReserved.Should().Be(10);
        (await check.InventoryReservations.CountAsync(
                row => row.InventoryId == seed.InventoryId && row.Status == ReservationStatus.Active))
            .Should().Be(10);
    }

    [Fact]
    public async Task A_release_is_idempotent_and_frees_the_stock_once()
    {
        var seed = await SeedAsync(quantity: 3);
        var reservation = await ReserveAsync(seed, 2);

        await using (var db = fixture.CreateContext())
        {
            var store = new StockStore(db);

            (await store.ReleaseReservationAsync(reservation!.Id, Now, default)).Should().BeTrue();
            (await store.ReleaseReservationAsync(reservation.Id, Now, default)).Should().BeFalse();
        }

        await using var check = fixture.CreateContext();
        var inventory = await check.Inventories.SingleAsync(candidate => candidate.Id == seed.InventoryId);

        inventory.QuantityReserved.Should().Be(0);
        inventory.QuantityOnHand.Should().Be(3);
    }

    [Fact]
    public async Task An_expired_hold_is_released_and_can_never_be_confirmed_afterwards()
    {
        var seed = await SeedAsync(quantity: 2);
        var reservation = await ReserveAsync(seed, 2, TimeSpan.FromSeconds(30));
        var later = Now.AddMinutes(5);

        await using (var db = fixture.CreateContext())
        {
            var store = new StockStore(db);

            (await store.ExpireDueReservationsAsync(later, 100, default)).Released.Should().Be(1);
            (await store.ExpireDueReservationsAsync(later, 100, default)).Released.Should().Be(0);

            // RACE-11: the hold expired at the same moment a payment arrived. The database says no.
            (await store.ConfirmReservationAsync(reservation!.Id, later, default)).Should().BeFalse();
        }

        await using var check = fixture.CreateContext();
        var inventory = await check.Inventories.SingleAsync(candidate => candidate.Id == seed.InventoryId);

        inventory.QuantityOnHand.Should().Be(2, "an expired hold must never consume stock");
        inventory.QuantityReserved.Should().Be(0);
    }

    [Fact]
    public async Task An_idempotency_key_returns_the_same_hold_and_reserves_once()
    {
        var seed = await SeedAsync(quantity: 5);

        var first = await ReserveAsync(seed, 2, idempotencyKey: "checkout-retry-1");
        var second = await ReserveAsync(seed, 2, idempotencyKey: "checkout-retry-1");

        first.Should().NotBeNull();
        second!.Id.Should().Be(first!.Id, "a retried hold is the same hold, not a second one");

        await using var check = fixture.CreateContext();
        var inventory = await check.Inventories.SingleAsync(candidate => candidate.Id == seed.InventoryId);

        inventory.QuantityReserved.Should().Be(2, "the retry must not reserve the units twice");
        (await check.InventoryReservations.CountAsync(
                row => row.SellerOfferId == seed.OfferId && row.IdempotencyKey == "checkout-retry-1"))
            .Should().Be(1);
    }

    [Fact]
    public async Task A_hold_past_its_ttl_is_refused_before_the_sweeper_runs()
    {
        var seed = await SeedAsync(quantity: 2);
        var reservation = await ReserveAsync(seed, 2, TimeSpan.FromSeconds(30));
        var afterTtl = Now.AddSeconds(31);

        await using (var db = fixture.CreateContext())
        {
            var store = new StockStore(db);

            // RACE-02: the sweep has not run yet, but the hold already expired. Payment loses.
            (await store.ConfirmReservationAsync(reservation!.Id, afterTtl, default)).Should().BeFalse();

            await using var check = fixture.CreateContext();
            var pending = await check.InventoryReservations
                .SingleAsync(candidate => candidate.Id == reservation.Id);
            pending.Status.Should().Be(ReservationStatus.Active, "only the sweep settles an expired hold");
        }

        await using var unchanged = fixture.CreateContext();
        var inventory = await unchanged.Inventories.SingleAsync(candidate => candidate.Id == seed.InventoryId);

        inventory.QuantityOnHand.Should().Be(2);
        inventory.QuantityReserved.Should().Be(2);

        // The sweeper then releases the same hold once.
        await using (var db = fixture.CreateContext())
        {
            (await new StockStore(db).ExpireDueReservationsAsync(afterTtl, 100, default)).Released.Should().Be(1);
        }
    }

    [Fact]
    public async Task Confirm_and_expire_racing_have_exactly_one_winner()
    {
        var seed = await SeedAsync(quantity: 4);
        var reservation = await ReserveAsync(seed, 2, TimeSpan.FromSeconds(30));
        var beforeTtl = Now.AddSeconds(29);
        var afterTtl = Now.AddSeconds(31);

        await using (var confirmDb = fixture.CreateContext())
        await using (var expireDb = fixture.CreateContext())
        {
            var confirmStore = new StockStore(confirmDb);
            var expireStore = new StockStore(expireDb);

            // RACE-02: the sweep and the payment meet at the boundary; the row predicate lets one win.
            var claim = confirmStore.ConfirmReservationAsync(reservation!.Id, beforeTtl, default);
            var sweep = expireStore.ExpireDueReservationsAsync(afterTtl, 100, default);

            await Task.WhenAll((Task)claim, (Task)sweep);

            var claimed = await claim;
            var expired = await sweep;

            ((claimed ? 1 : 0) + expired.Released).Should().Be(1,
                "exactly one of the payment and the sweep may settle the hold");
        }

        await using var check = fixture.CreateContext();
        var inventory = await check.Inventories.SingleAsync(candidate => candidate.Id == seed.InventoryId);
        var settled = await check.InventoryReservations.SingleAsync(candidate => candidate.Id == reservation!.Id);

        inventory.QuantityReserved.Should().Be(0);
        settled.Status.Should().BeOneOf(ReservationStatus.Confirmed, ReservationStatus.Expired);

        if (settled.Status == ReservationStatus.Confirmed)
        {
            inventory.QuantityOnHand.Should().Be(2, "the paid hold consumes the units once");
        }
        else
        {
            inventory.QuantityOnHand.Should().Be(4, "an expired hold never consumes stock");
        }
    }

    [Fact]
    public async Task A_confirmed_hold_moves_the_units_once()
    {
        var seed = await SeedAsync(quantity: 5);
        var reservation = await ReserveAsync(seed, 2);

        await using (var db = fixture.CreateContext())
        {
            var store = new StockStore(db);

            (await store.ConfirmReservationAsync(reservation!.Id, Now, default)).Should().BeTrue();
            (await store.ConfirmReservationAsync(reservation.Id, Now, default)).Should().BeFalse();
        }

        await using var check = fixture.CreateContext();
        var inventory = await check.Inventories.SingleAsync(candidate => candidate.Id == seed.InventoryId);

        inventory.QuantityOnHand.Should().Be(3);
        inventory.QuantityReserved.Should().Be(0);
    }

    [Fact]
    public async Task Concurrent_decrements_never_go_below_zero()
    {
        var seed = await SeedAsync(quantity: 2);

        var outcomes = await Task.WhenAll(Enumerable.Range(0, 10).Select(async index =>
        {
            await using var db = fixture.CreateContext();
            var inventory = await db.Inventories.SingleAsync(candidate => candidate.Id == seed.InventoryId);

            return await new StockStore(db).TryRecordStockAsync(
                inventory, -1, InventoryTransactionType.Adjustment, "adjustment", null,
                "Test", inventory.Id, Now.AddMinutes(index), default);
        }));

        outcomes.Count(value => value is not null).Should().Be(2);

        await using var check = fixture.CreateContext();
        var stored = await check.Inventories.SingleAsync(candidate => candidate.Id == seed.InventoryId);

        stored.QuantityOnHand.Should().Be(0, "stock can never be negative");
    }

    [Fact]
    public async Task A_correction_below_the_reserved_quantity_is_refused()
    {
        var seed = await SeedAsync(quantity: 5);
        await ReserveAsync(seed, 4);

        await using var db = fixture.CreateContext();
        var inventory = await db.Inventories.SingleAsync(candidate => candidate.Id == seed.InventoryId);

        var below = await new StockStore(db).TryRecordStockAsync(
            inventory, -2, InventoryTransactionType.Correction, "correction", null,
            "Test", inventory.Id, Now, default);

        below.Should().BeNull("5 - 2 = 3 would go below the 4 reserved units");

        // Exactly down to the reserved level is allowed: those units are still held, not lost.
        var exact = await new StockStore(db).TryRecordStockAsync(
            inventory, -1, InventoryTransactionType.Correction, "correction", null,
            "Test", inventory.Id, Now, default);

        exact.Should().Be(4);
    }

    [Fact]
    public async Task The_ledger_is_append_only_and_reconciles_with_the_on_hand_count()
    {
        var seed = await SeedAsync(quantity: 5);
        var reservation = await ReserveAsync(seed, 2);

        await using (var db = fixture.CreateContext())
        {
            var inventory = await db.Inventories.SingleAsync(candidate => candidate.Id == seed.InventoryId);
            var store = new StockStore(db);

            await store.TryRecordStockAsync(
                inventory, 5, InventoryTransactionType.StockIn, "received", null, "Test", inventory.Id, Now, default);
            await store.ConfirmReservationAsync(reservation!.Id, Now, default);

            // The database, not only the domain, refuses to rewrite history.
            var update = async () => await db.Database.ExecuteSqlRawAsync("UPDATE inventory_transactions SET quantity_delta = 0");
            var delete = async () => await db.Database.ExecuteSqlRawAsync("DELETE FROM inventory_transactions");

            (await update.Should().ThrowAsync<PostgresException>())
                .Which.MessageText.Should().Contain("append-only");
            (await delete.Should().ThrowAsync<PostgresException>())
                .Which.MessageText.Should().Contain("append-only");
        }

        await using var check = fixture.CreateContext();
        var final = await check.Inventories.SingleAsync(candidate => candidate.Id == seed.InventoryId);

        var sum = await check.InventoryTransactions
            .Where(entry => entry.InventoryId == seed.InventoryId)
            .SumAsync(entry => entry.QuantityDelta);

        sum.Should().Be(final.QuantityOnHand, "the ledger is the history of on-hand changes");
        final.QuantityOnHand.Should().Be(8);
    }

    [Fact]
    public async Task Another_company_cannot_read_or_find_the_offer_or_its_stock()
    {
        var seed = await SeedAsync(quantity: 4);
        var intruder = Guid.NewGuid();

        await using var db = fixture.CreateContext();
        var store = new OffersStore(db);

        (await store.FindVendorOfferAsync(intruder, seed.OfferId, default)).Should().BeNull();
        (await store.FindInventoryAsync(intruder, seed.InventoryId, default)).Should().BeNull();
        (await store.FindVendorOfferAsync(seed.CompanyId, seed.OfferId, default)).Should().NotBeNull();

        var (items, total) = await store.ListInventoryAsync(
            new SouqSmart.Application.Common.Abstractions.VendorInventoryFilter(
                intruder, null, null, false, false, "sku", 1, 20),
            default);

        total.Should().Be(0);
        items.Should().BeEmpty();
    }

    private async Task<InventoryReservation?> ReserveAsync(
        Seed seed,
        int quantity,
        TimeSpan? ttl = null,
        string? idempotencyKey = null)
    {
        await using var db = fixture.CreateContext();

        return await new StockStore(db).CreateReservationAsync(
            seed.OfferId, seed.InventoryId, quantity, ttl ?? TimeSpan.FromMinutes(15), idempotencyKey, Now, default);
    }

    private sealed record Seed(Guid CompanyId, Guid OfferId, Guid InventoryId);

    /// <summary>A published product, an approved company and one offer with stock.</summary>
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

        var category = Category.Create(null, $"cat-{Guid.NewGuid():N}"[..20], "تصنيف", "Category", null, null, null, 0, Now);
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

        // The approval workflow is S2's; this test only needs an approved row.
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE companies SET status = 'Approved' WHERE id = {0}", company.Id);

        var offer = SellerOffer.Create(
            product.Id, variant.Id, company.Id, 199.99m, null, 1, null, null, null, true, Now);
        db.SellerOffers.Add(offer);

        var inventory = Inventory.Create(offer.Id, company.Id, variant.Id, quantity, 1, Now);
        db.Inventories.Add(inventory);

        // The opening stock is a real stock change, so it has its ledger row too.
        db.InventoryTransactions.Add(InventoryTransaction.ForHold(
            inventory.Id, offer.Id, InventoryTransactionType.StockIn, quantity, quantity, null, Now, "Opening stock"));

        await db.SaveChangesAsync();

        return new Seed(company.Id, offer.Id, inventory.Id);
    }
}
