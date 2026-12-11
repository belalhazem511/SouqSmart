using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SouqSmart.API.HostedServices;
using SouqSmart.Application;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S5.Database;

/// <summary>
/// The expiry worker as the host runs it: the real hosted service, resolved through its real DI
/// graph (MediatR pipeline, the EF stock store, the EF offers store), against real PostgreSQL, with
/// a controllable clock.
///
/// Why the unit tests missed the original defect: every stock test called
/// <c>StockStore.ExpireDueReservationsAsync</c> directly. The failing part was the wiring between
/// the hosted service and the MediatR pipeline — the sweep ran as an ordinary request with no
/// caller and the authorization behavior refused it. Only a test that resolves the hosted service
/// sees that layer at all.
///
/// To see this test fail on the old behaviour, delete <c>IInternalSystemRequest</c> from
/// <see cref="SouqSmart.Application.Features.Catalog.Offers.ExpireReservationsCommand"/>: the
/// command then needs a caller, the pass throws `UnAuthorizedException`, and no stock is released.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class ReservationExpiryServiceTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task The_hosted_service_releases_an_expired_hold_and_restores_the_stock()
    {
        var seed = await SeedAsync(quantity: 3);
        var reservation = await ReserveAsync(seed, 2, Now, TimeSpan.FromSeconds(30));

        var (provider, service, log) = Build(Now.AddMinutes(1));

        try
        {
            var result = await service.RunOnceAsync(default);

            result.Released.Should().Be(1);
            result.FailedReservationIds.Should().BeEmpty();

            // No caller exists for a worker. The old wiring logged UnAuthorizedException here.
            log.ErrorMessages.Should().NotContain(
                message => message.Contains("UnAuthorized", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            await provider.DisposeAsync();
        }

        await using var check = fixture.CreateContext();
        var stored = await check.InventoryReservations.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == reservation!.Id);

        stored.Status.Should().Be(ReservationStatus.Expired);

        var inventory = await check.Inventories.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == seed.InventoryId);

        inventory.QuantityOnHand.Should().Be(3, "expiry never removes goods");
        inventory.QuantityReserved.Should().Be(0);

        var released = await check.InventoryTransactions.AsNoTracking()
            .Where(entry => entry.ReferenceId == reservation!.Id)
            .ToListAsync();

        released.Should().ContainSingle("exactly one ledger row per release");
        released[0].Type.Should().Be(InventoryTransactionType.Release);
        released[0].QuantityDelta.Should().Be(0, "expiry changes the reserved count, not on-hand");

        var sum = await check.InventoryTransactions
            .Where(entry => entry.InventoryId == seed.InventoryId)
            .SumAsync(entry => entry.QuantityDelta);

        sum.Should().Be(inventory.QuantityOnHand, "the ledger still reconciles after a release");
    }

    [Fact]
    public async Task A_hold_still_inside_its_ttl_is_untouched()
    {
        var seed = await SeedAsync(quantity: 3);
        var reservation = await ReserveAsync(seed, 2, Now, TimeSpan.FromMinutes(15));

        var (provider, service, _) = Build(Now.AddMinutes(1));

        try
        {
            var result = await service.RunOnceAsync(default);

            result.Released.Should().Be(0);
        }
        finally
        {
            await provider.DisposeAsync();
        }

        await using var check = fixture.CreateContext();
        (await check.InventoryReservations.AsNoTracking()
                .SingleAsync(candidate => candidate.Id == reservation!.Id))
            .Status.Should().Be(ReservationStatus.Active);

        var inventory = await check.Inventories.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == seed.InventoryId);

        inventory.QuantityReserved.Should().Be(2);
    }

    [Fact]
    public async Task A_second_pass_releases_nothing_and_writes_no_second_ledger_row()
    {
        var seed = await SeedAsync(quantity: 3);
        var reservation = await ReserveAsync(seed, 2, Now, TimeSpan.FromSeconds(30));

        var (provider, service, _) = Build(Now.AddMinutes(1));

        try
        {
            (await service.RunOnceAsync(default)).Released.Should().Be(1);
            (await service.RunOnceAsync(default)).Released.Should().Be(0, "the row is no longer Active");
        }
        finally
        {
            await provider.DisposeAsync();
        }

        await using var check = fixture.CreateContext();

        (await check.InventoryTransactions.AsNoTracking()
                .CountAsync(entry => entry.ReferenceId == reservation!.Id && entry.Type == InventoryTransactionType.Release))
            .Should().Be(1);
    }

    [Fact]
    public async Task A_confirmed_hold_is_never_released_by_the_sweep()
    {
        var seed = await SeedAsync(quantity: 4);
        var reservation = await ReserveAsync(seed, 2, Now, TimeSpan.FromSeconds(30));

        await using (var confirm = fixture.CreateContext())
        {
            (await new StockStore(confirm).ConfirmReservationAsync(reservation!.Id, Now, default))
                .Should().BeTrue();
        }

        var (provider, service, _) = Build(Now.AddHours(2));

        try
        {
            (await service.RunOnceAsync(default)).Released.Should().Be(0);
        }
        finally
        {
            await provider.DisposeAsync();
        }

        await using var check = fixture.CreateContext();
        var stored = await check.InventoryReservations.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == reservation.Id);

        stored.Status.Should().Be(ReservationStatus.Confirmed);

        var inventory = await check.Inventories.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == seed.InventoryId);

        inventory.QuantityOnHand.Should().Be(2, "the paid hold consumed the units once");
        inventory.QuantityReserved.Should().Be(0);
    }

    private (ServiceProvider Provider, ReservationExpiryService Service, CapturingLogger Log) Build(
        DateTimeOffset now)
    {
        var log = new CapturingLogger();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddScoped(_ => new SouqSmartDbContext(fixture.Options));
        services.AddScoped<IStockStore, StockStore>();
        services.AddSingleton<ICallerContextAccessor>(new NoCallerAccessor());
        services.AddSingleton<TimeProvider>(new FixedClock(now));
        services.AddSingleton<ILogger<ReservationExpiryService>>(log);
        services.AddSingleton<ReservationExpiryService>();
        services.Configure<ReservationExpiryOptions>(options =>
        {
            options.Enabled = true;
            options.BatchSize = 200;
        });

        var provider = services.BuildServiceProvider();

        return (provider, provider.GetRequiredService<ReservationExpiryService>(), log);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class NoCallerAccessor : ICallerContextAccessor
    {
        public CallerContext? Caller => null;
    }

    private sealed class CapturingLogger : ILogger<ReservationExpiryService>
    {
        public List<string> ErrorMessages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
            {
                ErrorMessages.Add($"{formatter(state, exception)} {exception?.Message}");
            }
        }
    }

    private async Task<InventoryReservation?> ReserveAsync(
        Seed seed,
        int quantity,
        DateTimeOffset now,
        TimeSpan ttl)
    {
        await using var db = fixture.CreateContext();

        return await new StockStore(db).CreateReservationAsync(
            seed.OfferId, seed.InventoryId, quantity, ttl, null, now, default);
    }

    private sealed record Seed(Guid OfferId, Guid InventoryId);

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

        var inventory = Inventory.Create(offer.Id, company.Id, variant.Id, quantity, 1, Now);
        db.Inventories.Add(inventory);

        db.InventoryTransactions.Add(InventoryTransaction.ForHold(
            inventory.Id, offer.Id, InventoryTransactionType.StockIn, quantity, quantity, null, Now,
            "Opening stock"));

        await db.SaveChangesAsync();

        return new Seed(offer.Id, inventory.Id);
    }
}
