using System.Text.Json;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.API.HostedServices;
using SouqSmart.Application;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Orders;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S7.Database;

/// <summary>
/// The S7 concurrency proofs on real PostgreSQL. Every test opens its own DbContext per parallel
/// task and drives the real command handler through the real MediatR pipeline and the EF stores, so
/// row locks, the unique indexes and the transaction claims are the database's, not the test's.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class CheckoutConcurrencyTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Twenty_concurrent_confirms_with_one_key_make_exactly_one_order_and_replay_it()
    {
        var offer = await SeedOfferAsync(stock: 10);
        var buyer = await SeedBuyerAsync(offer, quantity: 1);

        var attempts = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => ConfirmAsync(buyer.UserId, "shared-key", 25m)));

        attempts.Should().OnlyContain(attempt => attempt.Ok, "a retry of a completed key replays 2xx");
        attempts.Select(attempt => attempt.Body!.OrderId).Distinct().Should().ContainSingle();
        attempts.Select(attempt => attempt.Body!.OrderNumber).Distinct().Should().ContainSingle();

        var fingerprints = attempts
            .Select(attempt => JsonSerializer.Serialize(attempt.Body))
            .Distinct()
            .ToArray();
        fingerprints.Should().HaveCount(1, "all 20 callers receive the identical stored response");

        await using var db = fixture.CreateContext();
        (await db.Orders.CountAsync(order => order.CustomerUserId == buyer.UserId)).Should().Be(1);
        (await db.IdempotencyRecords.CountAsync(record =>
            record.Scope == "checkout.confirm" && record.ResourceId == attempts[0].Body!.OrderId)).Should().Be(1);
        (await db.InventoryReservations.CountAsync(reservation => reservation.SellerOfferId == offer.OfferId)).Should().Be(1);

        var inventory = await db.Inventories.AsNoTracking().SingleAsync(row => row.Id == offer.InventoryId);
        inventory.QuantityOnHand.Should().Be(9, "one unit was sold once");
        inventory.QuantityReserved.Should().Be(0);
    }

    [Fact]
    public async Task The_same_key_with_a_different_payload_is_refused_and_writes_nothing()
    {
        var offer = await SeedOfferAsync(stock: 10);
        var buyer = await SeedBuyerAsync(offer, quantity: 1);

        (await ConfirmAsync(buyer.UserId, "reused-key", 25m)).Ok.Should().BeTrue();

        var reused = await ConfirmAsync(buyer.UserId, "reused-key", 24m);

        reused.Ok.Should().BeFalse();
        reused.Code.Should().Be(ErrorCodes.IdempotencyKeyReused);

        await using var db = fixture.CreateContext();
        (await db.Orders.CountAsync(order => order.CustomerUserId == buyer.UserId)).Should().Be(1);
    }

    [Fact]
    public async Task Twenty_different_keys_on_one_cart_convert_the_cart_once()
    {
        var offer = await SeedOfferAsync(stock: 10);
        var buyer = await SeedBuyerAsync(offer, quantity: 1);

        var attempts = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(index => ConfirmAsync(buyer.UserId, $"cart-key-{index}", 25m)));

        attempts.Count(attempt => attempt.Ok).Should().Be(1, "the cart converts exactly once");
        attempts.Where(attempt => !attempt.Ok)
            .Should().OnlyContain(attempt => attempt.Code == ErrorCodes.CartEmpty);

        await using var db = fixture.CreateContext();
        (await db.Orders.CountAsync(order => order.CustomerUserId == buyer.UserId)).Should().Be(1);
        (await db.Carts.AsNoTracking().SingleAsync(cart => cart.Id == buyer.CartId)).Status
            .Should().Be(CartStatus.Converted);
    }

    [Fact]
    public async Task The_checkout_response_equals_the_committed_rows()
    {
        var offer = await SeedOfferAsync(stock: 4);
        var buyer = await SeedBuyerAsync(offer, quantity: 2);

        var attempt = await ConfirmAsync(buyer.UserId, "response-equality", 50m);
        attempt.Ok.Should().BeTrue();

        await using var db = fixture.CreateContext();
        var order = await db.Orders.AsNoTracking().SingleAsync(row => row.Id == attempt.Body!.OrderId);
        var vendorOrder = await db.VendorOrders.AsNoTracking().SingleAsync(row => row.OrderId == order.Id);
        var items = await db.OrderItems.AsNoTracking().Where(row => row.OrderId == order.Id).ToListAsync();
        var group = await db.PaymentGroups.AsNoTracking().SingleAsync(row => row.OrderId == order.Id);

        attempt.Body!.OrderNumber.Should().Be(order.OrderNumber);
        attempt.Body.Status.Should().Be(order.Status.ToString());
        attempt.Body.GrandTotal.Should().Be(order.GrandTotal);
        attempt.Body.PaymentGroupId.Should().Be(group.Id);
        attempt.Body.VendorOrders.Should().ContainSingle();
        attempt.Body.VendorOrders[0].Id.Should().Be(vendorOrder.Id);
        attempt.Body.VendorOrders[0].VendorOrderNumber.Should().Be(vendorOrder.VendorOrderNumber);
        attempt.Body.VendorOrders[0].Status.Should().Be(vendorOrder.Status.ToString());
        attempt.Body.VendorOrders[0].Subtotal.Should().Be(vendorOrder.Subtotal);
        vendorOrder.Subtotal.Should().Be(items.Sum(item => item.LineTotal));
        items.Should().OnlyContain(item => item.UnitPrice == offer.Price);
    }

    [Fact]
    public async Task Two_customers_racing_for_the_last_unit_have_one_winner_and_no_leaked_reservation()
    {
        var offer = await SeedOfferAsync(stock: 1);
        var first = await SeedBuyerAsync(offer, quantity: 1);
        var second = await SeedBuyerAsync(offer, quantity: 1);

        var attempts = await Task.WhenAll(
            ConfirmAsync(first.UserId, "last-unit-a", 25m),
            ConfirmAsync(second.UserId, "last-unit-b", 25m));

        attempts.Count(attempt => attempt.Ok).Should().Be(1);

        // The checkout contract has one stock code (docs/backend/contracts/cart-checkout.md,
        // RACE-01): the loser is told the stock is gone, never which internal path lost the race.
        attempts.Single(attempt => !attempt.Ok).Code.Should().Be(ErrorCodes.OutOfStock);

        await using var db = fixture.CreateContext();
        var inventory = await db.Inventories.AsNoTracking().SingleAsync(row => row.Id == offer.InventoryId);
        inventory.QuantityOnHand.Should().Be(0);
        inventory.QuantityReserved.Should().Be(0, "the loser's hold is rolled back, not leaked");

        (await db.Orders.CountAsync(order =>
            order.CustomerUserId == first.UserId || order.CustomerUserId == second.UserId)).Should().Be(1);
        (await db.InventoryReservations.CountAsync(reservation => reservation.SellerOfferId == offer.OfferId)).Should().Be(1);

        var loser = attempts[0].Ok ? second : first;
        (await db.Carts.AsNoTracking().SingleAsync(cart => cart.Id == loser.CartId)).Status
            .Should().Be(CartStatus.Active, "a failed checkout leaves the cart usable");
    }

    [Fact]
    public async Task A_coupon_with_three_redemptions_survives_three_times_that_many_concurrent_checkouts()
    {
        var coupon = await SeedCouponAsync(maxRedemptions: 3, maxPerUser: 1);
        var buyers = new List<Buyer>();
        var offers = new List<OfferSeed>();

        // One offer per buyer: the only row the nine checkouts share is the coupon, so the barrier
        // below really synchronizes the redemption step instead of the inventory row lock.
        for (var index = 0; index < 9; index++)
        {
            var offer = await SeedOfferAsync(stock: 2);
            offers.Add(offer);
            buyers.Add(await SeedBuyerAsync(offer, quantity: 1, couponId: coupon.Id));
        }

        // A barrier after the reservation makes every checkout reach the redemption counter together.
        // Blocking waits need real threads, so give the pool enough of them up front.
        ThreadPool.GetMinThreads(out var workerThreads, out var completionThreads);
        ThreadPool.SetMinThreads(Math.Max(workerThreads, 32), Math.Max(completionThreads, 32));
        using var barrier = new Barrier(buyers.Count);
        var gate = new BarrierFaultInjector(barrier, "after-reserve");

        var attempts = await Task.WhenAll(buyers.Select(buyer =>
            ConfirmAsync(buyer.UserId, $"coupon-{buyer.UserId:N}", 20m, fault: gate)));

        attempts.Count(attempt => attempt.Ok).Should().Be(3);
        attempts.Where(attempt => !attempt.Ok)
            .Should().OnlyContain(attempt => attempt.Code == ErrorCodes.CouponExhausted);

        await using var db = fixture.CreateContext();
        (await db.CouponUsages.CountAsync(usage => usage.CouponId == coupon.Id)).Should().Be(3);
        (await db.Coupons.AsNoTracking().SingleAsync(row => row.Id == coupon.Id)).RedeemedCount.Should().Be(3);
        (await db.Orders.CountAsync(order => order.CouponId == coupon.Id)).Should().Be(3);
        var inventoryRows = await db.Inventories.AsNoTracking()
            .Where(row => offers.Select(offer => offer.InventoryId).Contains(row.Id))
            .ToListAsync();
        inventoryRows.Should().OnlyContain(row => row.QuantityReserved == 0);
        inventoryRows.Sum(row => row.QuantityOnHand).Should().Be(15, "only the three winners took a unit");
    }

    [Fact]
    public async Task The_per_user_coupon_limit_refuses_a_second_redemption_after_the_first_cart_converts()
    {
        var offer = await SeedOfferAsync(stock: 10);
        var coupon = await SeedCouponAsync(maxRedemptions: 10, maxPerUser: 1);
        var buyer = await SeedBuyerAsync(offer, quantity: 1, couponId: coupon.Id);

        (await ConfirmAsync(buyer.UserId, "per-user-1", 20m)).Ok.Should().BeTrue();

        await using (var db = fixture.CreateContext())
        {
            var cart = Cart.CreateForUser(buyer.UserId, Now);
            db.Carts.Add(cart);
            db.CartItems.Add(CartItem.Create(cart.Id, offer.OfferId, 1, 25m, "EGP", Now));
            cart.ApplyCoupon(coupon.Id, Now);
            await db.SaveChangesAsync();
        }

        var second = await ConfirmAsync(buyer.UserId, "per-user-2", 20m);

        second.Ok.Should().BeFalse();
        second.Code.Should().Be(ErrorCodes.CouponExhausted);

        await using var check = fixture.CreateContext();
        (await check.CouponUsages.CountAsync(usage => usage.UserAccountId == buyer.UserId)).Should().Be(1);
    }

    [Fact]
    public async Task Fifty_parallel_checkouts_produce_fifty_distinct_order_numbers()
    {
        var offer = await SeedOfferAsync(stock: 60);
        var buyers = new List<Buyer>();

        for (var index = 0; index < 50; index++)
        {
            buyers.Add(await SeedBuyerAsync(offer, quantity: 1));
        }

        var attempts = await Task.WhenAll(buyers.Select(buyer =>
            ConfirmAsync(buyer.UserId, $"number-{buyer.UserId:N}", 25m)));

        attempts.Should().OnlyContain(attempt => attempt.Ok);

        var numbers = attempts.Select(attempt => attempt.Body!.OrderNumber).ToArray();
        numbers.Distinct().Should().HaveCount(50);
        numbers.Should().OnlyContain(number => number.StartsWith("SS-2026-"));
    }

    [Fact]
    public async Task Carts_with_the_same_items_in_opposite_order_never_deadlock()
    {
        var first = await SeedOfferAsync(stock: 25, price: 25m);
        var second = await SeedOfferAsync(stock: 25, price: 30m);

        var buyers = new List<Buyer>();
        for (var index = 0; index < 10; index++)
        {
            buyers.Add(await SeedBuyerAsync(first.OfferId, second.OfferId, quantity: 1, reverse: false));
            buyers.Add(await SeedBuyerAsync(first.OfferId, second.OfferId, quantity: 1, reverse: true));
        }

        var attempts = await Task.WhenAll(buyers.Select(buyer =>
            ConfirmAsync(buyer.UserId, $"deadlock-{buyer.UserId:N}", 55m)));

        attempts.Should().OnlyContain(attempt => attempt.Ok, "the reservation order is the same for every cart");

        await using var db = fixture.CreateContext();
        var rows = await db.Inventories.AsNoTracking()
            .Where(row => row.Id == first.InventoryId || row.Id == second.InventoryId)
            .ToListAsync();

        rows.Should().OnlyContain(row => row.QuantityReserved == 0 && row.QuantityOnHand == 5);
    }

    [Fact]
    public async Task A_failure_between_reserve_and_commit_leaves_no_order_and_no_stock_change()
    {
        var offer = await SeedOfferAsync(stock: 5);
        var coupon = await SeedCouponAsync(maxRedemptions: 5, maxPerUser: 5);
        var buyer = await SeedBuyerAsync(offer, quantity: 2, couponId: coupon.Id);

        var failed = await ConfirmAsync(
            buyer.UserId,
            "fault-key",
            40m,
            fault: new StageFaultInjector("after-reserve"));

        failed.Ok.Should().BeFalse();
        failed.Error.Should().Contain("after-reserve");

        await using var db = fixture.CreateContext();
        (await db.Orders.CountAsync(order => order.CustomerUserId == buyer.UserId)).Should().Be(0);
        (await db.InventoryReservations.CountAsync(reservation => reservation.SellerOfferId == offer.OfferId)).Should().Be(0);
        (await db.IdempotencyRecords.CountAsync(record => record.KeyHash == KeyHash("fault-key"))).Should().Be(0,
            "the claim rolls back with the order");
        (await db.CouponUsages.CountAsync(usage => usage.CouponId == coupon.Id)).Should().Be(0);
        (await db.Coupons.AsNoTracking().SingleAsync(row => row.Id == coupon.Id)).RedeemedCount.Should().Be(0);

        var inventory = await db.Inventories.AsNoTracking().SingleAsync(row => row.Id == offer.InventoryId);
        inventory.QuantityOnHand.Should().Be(5);
        inventory.QuantityReserved.Should().Be(0);
    }

    [Fact]
    public async Task Cancel_and_expiry_racing_restore_stock_exactly_once()
    {
        var offer = await SeedOfferAsync(stock: 5);
        var buyer = await SeedBuyerAsync(offer, quantity: 1);
        var confirmation = await ConfirmAsync(buyer.UserId, "cancel-expiry", 25m);
        confirmation.Ok.Should().BeTrue();

        var later = Now.AddMinutes(45);

        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE orders SET placed_at = {0} WHERE id = {1}", Now, confirmation.Body!.OrderId);
        }

        var cancel = CancelAsync(buyer.UserId, confirmation.Body!.OrderId, later);
        var expiry = ExpireAsync(later);
        await Task.WhenAll(cancel, expiry);

        await using var check = fixture.CreateContext();
        var order = await check.Orders.AsNoTracking().SingleAsync(row => row.Id == confirmation.Body!.OrderId);
        order.Status.Should().Be(OrderStatus.Cancelled);

        var vendorOrder = await check.VendorOrders.AsNoTracking()
            .SingleAsync(row => row.OrderId == confirmation.Body!.OrderId);
        vendorOrder.Status.Should().Be(VendorOrderStatus.Cancelled);

        var inventory = await check.Inventories.AsNoTracking().SingleAsync(row => row.Id == offer.InventoryId);
        inventory.QuantityOnHand.Should().Be(5, "the cancelled order returned its unit once");
        inventory.QuantityReserved.Should().Be(0);

        var returns = await check.InventoryTransactions.AsNoTracking()
            .CountAsync(entry => entry.ReferenceId == confirmation.Body!.OrderId
                                 && entry.Type == InventoryTransactionType.Return);
        returns.Should().Be(1, "RACE-17: cancel and expiry cannot both restore the stock");

        var ledgerSum = await check.InventoryTransactions.AsNoTracking()
            .Where(entry => entry.InventoryId == offer.InventoryId)
            .SumAsync(entry => entry.QuantityDelta);
        ledgerSum.Should().Be(inventory.QuantityOnHand, "the ledger still reconciles");
    }

    [Fact]
    public async Task Two_vendor_transitions_racing_from_the_same_state_have_one_winner()
    {
        var offer = await SeedOfferAsync(stock: 5);
        var buyer = await SeedBuyerAsync(offer, quantity: 1);
        var confirmation = await ConfirmAsync(buyer.UserId, "vendor-race", 25m);
        var vendorOrderId = confirmation.Body!.VendorOrders.Single().Id;

        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE vendor_orders SET status = 'Paid' WHERE id = {0}", vendorOrderId);
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE orders SET status = 'Paid' WHERE id = {0}", confirmation.Body.OrderId);
        }

        var accept = VendorTransitionAsync(offer.CompanyId, offer.VendorUserId, vendorOrderId, "Processing");
        var reject = VendorTransitionAsync(offer.CompanyId, offer.VendorUserId, vendorOrderId, "Cancelled");
        var results = await Task.WhenAll(accept, reject);

        results.Count(result => result is null).Should().Be(1, "one transition wins, the other gets 409");

        await using var check = fixture.CreateContext();
        var vendorOrder = await check.VendorOrders.AsNoTracking().SingleAsync(row => row.Id == vendorOrderId);
        var parent = await check.Orders.AsNoTracking().SingleAsync(row => row.Id == confirmation.Body.OrderId);

        vendorOrder.Status.Should().BeOneOf(VendorOrderStatus.Processing, VendorOrderStatus.Cancelled);

        if (vendorOrder.Status == VendorOrderStatus.Cancelled)
        {
            parent.Status.Should().Be(OrderStatus.Cancelled, "the parent is derived in the same transaction");
        }
        else
        {
            parent.Status.Should().Be(OrderStatus.Processing);
        }
    }

    [Fact]
    public async Task Illegal_vendor_transitions_are_refused_and_leave_the_row_unchanged()
    {
        var offer = await SeedOfferAsync(stock: 5);
        var buyer = await SeedBuyerAsync(offer, quantity: 1);
        var confirmation = await ConfirmAsync(buyer.UserId, "illegal-transition", 25m, paymentMethod: "BankTransfer");
        var vendorOrderId = confirmation.Body!.VendorOrders.Single().Id;

        // A prepaid (BankTransfer) order: PendingPayment -> Processing stays forbidden, the payment
        // must be confirmed first. COD is the one exception (see CodOrderTests).
        var outcome = await VendorTransitionAsync(offer.CompanyId, offer.VendorUserId, vendorOrderId, "Processing");

        outcome.Should().NotBeNull();
        outcome!.Code.Should().Be(ErrorCodes.Conflict);

        await using var check = fixture.CreateContext();
        (await check.VendorOrders.AsNoTracking().SingleAsync(row => row.Id == vendorOrderId)).Status
            .Should().Be(VendorOrderStatus.PendingPayment);
    }

    [Fact]
    public async Task The_payment_window_worker_runs_through_the_real_di_graph_and_a_double_sweep_is_a_no_op()
    {
        await ClearPendingOrdersAsync();
        var offer = await SeedOfferAsync(stock: 5);
        var buyer = await SeedBuyerAsync(offer, quantity: 1);
        var confirmation = await ConfirmAsync(buyer.UserId, "worker-key", 25m);
        confirmation.Ok.Should().BeTrue();
        await BackdateAsync(confirmation.Body!.OrderId, Now.AddHours(-1));

        await using var provider = BuildWorkerProvider(Now.AddHours(1));
        var service = provider.GetRequiredService<PaymentWindowExpiryService>();

        (await service.RunOnceAsync(default)).Should().Be(1);
        (await service.RunOnceAsync(default)).Should().Be(0, "the second pass finds no PendingPayment row");

        await using var check = fixture.CreateContext();
        (await check.Orders.AsNoTracking().SingleAsync(row => row.Id == confirmation.Body.OrderId)).Status
            .Should().Be(OrderStatus.Cancelled);
        (await check.InventoryTransactions.AsNoTracking().CountAsync(entry =>
            entry.ReferenceId == confirmation.Body.OrderId && entry.Type == InventoryTransactionType.Return))
            .Should().Be(1);
        (await check.Inventories.AsNoTracking().SingleAsync(row => row.Id == offer.InventoryId)).QuantityOnHand
            .Should().Be(5);
    }

    [Fact]
    public async Task A_crash_mid_batch_keeps_committed_orders_and_the_next_sweep_finishes_the_rest()
    {
        await ClearPendingOrdersAsync();
        var offer = await SeedOfferAsync(stock: 10);
        var orderIds = new List<Guid>();

        for (var index = 0; index < 3; index++)
        {
            var buyer = await SeedBuyerAsync(offer, quantity: 1);
            var confirmation = await ConfirmAsync(buyer.UserId, $"crash-{index}", 25m);
            confirmation.Ok.Should().BeTrue();
            orderIds.Add(confirmation.Body!.OrderId);
            await BackdateAsync(confirmation.Body.OrderId, Now.AddHours(-1));
        }

        await using var provider = BuildWorkerProvider(Now.AddHours(1));

        await using (var scope = provider.CreateAsyncScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var crash = () => sender.Send(new ExpireUnpaidOrdersCommand(100, FailAfterOrders: 1));
            await crash.Should().ThrowAsync<InvalidOperationException>();
        }

        await using (var check = fixture.CreateContext())
        {
            (await check.Orders.AsNoTracking().CountAsync(row =>
                orderIds.Contains(row.Id) && row.Status == OrderStatus.Cancelled))
                .Should().Be(1, "the first order committed before the crash");
        }

        var service = provider.GetRequiredService<PaymentWindowExpiryService>();
        (await service.RunOnceAsync(default)).Should().Be(2, "the next pass finishes the remaining orders");

        await using var final = fixture.CreateContext();
        (await final.Orders.AsNoTracking().CountAsync(row =>
            orderIds.Contains(row.Id) && row.Status == OrderStatus.Cancelled)).Should().Be(3);

        foreach (var orderId in orderIds)
        {
            (await final.InventoryTransactions.AsNoTracking().CountAsync(entry =>
                entry.ReferenceId == orderId && entry.Type == InventoryTransactionType.Return))
                .Should().Be(1, "each order restores stock exactly once across the crash");
        }
    }

    private async Task ClearPendingOrdersAsync()
    {
        // The sweep is global by design. Other tests in this class leave PendingPayment orders behind,
        // so the worker tests start from an empty due set and assert their own orders only.
        await using var db = fixture.CreateContext();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE orders SET status = 'Cancelled' WHERE status = 'PendingPayment'");
    }

    private async Task BackdateAsync(Guid orderId, DateTimeOffset placedAt)
    {
        await using var db = fixture.CreateContext();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE orders SET placed_at = {0} WHERE id = {1}", placedAt, orderId);
    }

    private ServiceProvider BuildWorkerProvider(DateTimeOffset now)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddScoped(_ => fixture.CreateContext());
        services.AddScoped<IOrderStore, OrderStore>();
        services.AddScoped<ICartStore, CartStore>();
        services.AddScoped<IOffersStore, OffersStore>();
        services.AddScoped<IStockStore, StockStore>();
        services.AddScoped<IIdentityStore, IdentityStore>();
        services.AddScoped<ICompanyStore, CompanyStore>();
        services.AddScoped<IFinanceStore, FinanceStore>();
        services.AddScoped<ICallerContextAccessor>(_ => new NullCaller());
        var fixedClock = new FixedClock(now);
        services.AddSingleton<TimeProvider>(fixedClock);
        services.AddSingleton<IClock>(new SouqSmart.Tests.S1.TimeProviderClock(fixedClock));
        services.AddSingleton<ICheckoutFaultInjector>(new NullCheckoutFaultInjector());
        services.Configure<PaymentWindowExpiryOptions>(options =>
        {
            options.Enabled = true;
            options.BatchSize = 50;
        });
        services.AddSingleton<PaymentWindowExpiryService>();

        return services.BuildServiceProvider();
    }

    private async Task<CheckoutAttempt> ConfirmAsync(
        Guid userId,
        string key,
        decimal expectedGrandTotal,
        ICheckoutFaultInjector? fault = null,
        string? couponCode = null,
        string paymentMethod = "Cod")
    {
        await using var provider = BuildProvider(userId, Now, fault: fault);

        try
        {
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var body = await mediator.Send(
                new ConfirmCheckoutCommand(null, null, paymentMethod, couponCode, null, expectedGrandTotal, key));

            return new CheckoutAttempt(true, body, null, null);
        }
        catch (AppException exception)
        {
            return new CheckoutAttempt(false, null, exception.Code, exception.Message);
        }
        catch (Exception exception)
        {
            return new CheckoutAttempt(false, null, "UNEXPECTED", exception.Message);
        }
    }

    private async Task<AppException?> CancelAsync(Guid userId, Guid orderId, DateTimeOffset now)
    {
        await using var provider = BuildProvider(userId, now);

        try
        {
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new CancelOrderCommand(orderId, "ChangedMind"));
            return null;
        }
        catch (AppException exception)
        {
            return exception;
        }
    }

    private async Task<int> ExpireAsync(DateTimeOffset now)
    {
        await using var provider = BuildProvider(Guid.NewGuid(), now);

        await using var scope = provider.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        return await mediator.Send(new ExpireUnpaidOrdersCommand(100));
    }

    private async Task<AppException?> VendorTransitionAsync(
        Guid companyId,
        Guid vendorUserId,
        Guid vendorOrderId,
        string status)
    {
        await using var provider = BuildProvider(vendorUserId, Now, companyId);

        try
        {
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new UpdateVendorOrderStatusCommand(vendorOrderId, status, "race"));
            return null;
        }
        catch (AppException exception)
        {
            return exception;
        }
    }

    private ServiceProvider BuildProvider(
        Guid userId,
        DateTimeOffset now,
        Guid? companyId = null,
        ICheckoutFaultInjector? fault = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddScoped(_ => fixture.CreateContext());
        services.AddScoped<IOrderStore, OrderStore>();
        services.AddScoped<ICartStore, CartStore>();
        services.AddScoped<IOffersStore, OffersStore>();
        services.AddScoped<IStockStore, StockStore>();
        services.AddScoped<IIdentityStore, IdentityStore>();
        services.AddScoped<ICompanyStore, CompanyStore>();
        services.AddScoped<IFinanceStore, FinanceStore>();
        services.AddScoped<ICallerContextAccessor>(_ => new FixedCaller(userId, companyId));
        var fixedClock = new FixedClock(now);
        services.AddSingleton<TimeProvider>(fixedClock);
        services.AddSingleton<IClock>(new SouqSmart.Tests.S1.TimeProviderClock(fixedClock));
        services.AddSingleton(fault ?? new NullCheckoutFaultInjector());

        return services.BuildServiceProvider();
    }

    private async Task<OfferSeed> SeedOfferAsync(int stock, decimal price = 25m)
    {
        await using var db = fixture.CreateContext();

        var companyType = CompanyType.Create(
            Guid.NewGuid(), $"s7-type-{Guid.NewGuid():N}"[..24], "بائع", "Seller");
        db.CompanyTypes.Add(companyType);

        var company = Company.CreateDraft(
            $"s7-seller-{Guid.NewGuid():N}"[..24], "بائع", "Seller", "بائع", "Seller",
            companyType.Id, $"s7-{Guid.NewGuid():N}@example.com",
            $"+201{Random.Shared.Next(100000000, 999999999)}", null, null, Now);
        db.Companies.Add(company);

        var category = Category.Create(
            null, $"s7-cat-{Guid.NewGuid():N}"[..20], "تصنيف", "Category", null, null, null, 0, Now);
        db.Categories.Add(category);

        var product = Product.Create(
            $"s7-phone-{Guid.NewGuid():N}"[..24], "هاتف", "Phone", "short", "short", "full", "full",
            null, category.Id, company.Id, Now);
        product.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now);
        db.Products.Add(product);

        var variant = ProductVariant.Create(
            product.Id, $"S7-{Guid.NewGuid():N}"[..16], "نسخة", "Variant", null,
            new Dictionary<string, string>(), null, null, null, null, true, Now);
        db.ProductVariants.Add(variant);

        await db.SaveChangesAsync();

        await db.Database.ExecuteSqlRawAsync(
            "UPDATE companies SET status = 'Approved' WHERE id = {0}", company.Id);

        var vendorUser = UserAccount.Register(
            $"s7-vendor-{Guid.NewGuid():N}@example.com", "hash", "Vendor", "One",
            AccountType.Individual, "en", Now);
        db.UserAccounts.Add(vendorUser);

        var offer = SellerOffer.Create(
            product.Id, variant.Id, company.Id, price, null, 1, null, null, null, true, Now);
        db.SellerOffers.Add(offer);

        var inventory = Inventory.Create(offer.Id, company.Id, variant.Id, stock, 1, Now);
        db.Inventories.Add(inventory);
        db.InventoryTransactions.Add(InventoryTransaction.ForHold(
            inventory.Id, offer.Id, InventoryTransactionType.StockIn, stock, stock, null, Now,
            "Opening stock"));

        await db.SaveChangesAsync();

        return new OfferSeed(company.Id, vendorUser.Id, offer.Id, variant.Id, inventory.Id, price);
    }

    private async Task<Coupon> SeedCouponAsync(int maxRedemptions, int maxPerUser)
    {
        await using var db = fixture.CreateContext();

        var coupon = Coupon.Create(
            $"S7{Guid.NewGuid():N}"[..10],
            CouponDiscountType.FixedAmount,
            5m,
            null,
            0m,
            maxRedemptions,
            maxPerUser,
            null,
            Now);

        db.Coupons.Add(coupon);
        await db.SaveChangesAsync();

        return coupon;
    }

    private async Task<Buyer> SeedBuyerAsync(
        OfferSeed offer,
        int quantity,
        Guid? couponId = null)
    {
        return await SeedBuyerAsync(offer.OfferId, null, quantity, couponId: couponId, price: offer.Price);
    }

    private async Task<Buyer> SeedBuyerAsync(
        Guid firstOfferId,
        Guid? secondOfferId,
        int quantity,
        bool reverse = false,
        Guid? couponId = null,
        decimal price = 25m)
    {
        await using var db = fixture.CreateContext();

        var user = UserAccount.Register(
            $"s7-buyer-{Guid.NewGuid():N}@example.com", "hash", "Buyer", "One",
            AccountType.Individual, "en", Now);
        db.UserAccounts.Add(user);

        var profile = CustomerProfile.Create(user.Id, "Buyer", "One", Now);
        db.CustomerProfiles.Add(profile);

        var cart = Cart.CreateForUser(user.Id, Now);
        db.Carts.Add(cart);

        if (reverse)
        {
            db.CartItems.Add(CartItem.Create(cart.Id, firstOfferId, quantity, price, "EGP", Now));
            db.CartItems.Add(CartItem.Create(cart.Id, secondOfferId!.Value, quantity, 30m, "EGP", Now));
        }
        else
        {
            db.CartItems.Add(CartItem.Create(cart.Id, firstOfferId, quantity, price, "EGP", Now));
            if (secondOfferId is { } other)
            {
                db.CartItems.Add(CartItem.Create(cart.Id, other, quantity, 30m, "EGP", Now));
            }
        }

        if (couponId is { } coupon)
        {
            cart.ApplyCoupon(coupon, Now);
        }

        await db.SaveChangesAsync();

        return new Buyer(user.Id, cart.Id);
    }

    private sealed record OfferSeed(
        Guid CompanyId, Guid VendorUserId, Guid OfferId, Guid VariantId, Guid InventoryId, decimal Price);

    private sealed record Buyer(Guid UserId, Guid CartId);

    private sealed record CheckoutAttempt(
        bool Ok,
        CheckoutConfirmationDto? Body,
        string? Code,
        string? Error);

    private static string KeyHash(string key) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(key))).ToLowerInvariant();

    private sealed class NullCaller : ICallerContextAccessor
    {
        public CallerContext? Caller => null;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FixedCaller(Guid userId, Guid? companyId) : ICallerContextAccessor
    {
        public CallerContext? Caller { get; } = new(
            userId,
            Guid.NewGuid(),
            companyId is null ? RoleCodes.Customer : RoleCodes.Vendor,
            companyId is null ? [RoleCodes.Customer] : [RoleCodes.Vendor],
            companyId is null
                ? Permissions.ForRoles([RoleCodes.Customer])
                : Permissions.ForRoles([RoleCodes.Vendor]).Concat(Permissions.ForCompanyContext()).ToArray(),
            companyId,
            companyId is null ? null : CompanyMembershipRole.Owner);
    }

    private sealed class StageFaultInjector(string stage) : ICheckoutFaultInjector
    {
        public void ThrowIfRequested(string currentStage)
        {
            if (currentStage == stage)
            {
                throw new InvalidOperationException($"Injected failure at {currentStage}.");
            }
        }
    }

    /// <summary>Waits for every parallel checkout at one stage, so the next step really overlaps.</summary>
    private sealed class BarrierFaultInjector(Barrier barrier, string stage) : ICheckoutFaultInjector
    {
        public void ThrowIfRequested(string currentStage)
        {
            if (currentStage == stage)
            {
                barrier.SignalAndWait(TimeSpan.FromSeconds(60));
            }
        }
    }
}
