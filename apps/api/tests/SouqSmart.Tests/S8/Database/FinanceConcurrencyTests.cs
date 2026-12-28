using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Authentication;
using SouqSmart.Application.Features.Finance;
using SouqSmart.Application.Features.Orders;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S8.Database;

/// <summary>
/// The S8 money proofs on real PostgreSQL: one capture out of twenty, one payment out of twenty
/// idempotent initiations, webhook replay, late capture, the payment-window interaction, the
/// retention job and the settlement formula. Every parallel task opens its own provider and DbContext,
/// so the row locks and unique indexes are the database's.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class FinanceConcurrencyTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Twenty_concurrent_confirmations_write_one_transition_one_ledger_row_and_one_audit()
    {
        var seed = await SeedOrderAsync();
        await SaveProofAsync(seed.PaymentId, "BANK-REF-1");

        var attempts = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => ConfirmAsync(seed.PaymentId, seed.UserId, admin: true)));

        attempts.Count(result => result is null).Should().Be(1, "exactly one confirmation may win");

        await using var db = fixture.CreateContext();
        var payment = await db.Payments.AsNoTracking().SingleAsync(row => row.Id == seed.PaymentId);
        payment.Status.Should().Be(PaymentStatus.Paid);
        payment.ReceivedById.Should().NotBeNull();

        var group = await db.PaymentGroups.AsNoTracking().SingleAsync(row => row.Id == seed.GroupId);
        group.Status.Should().Be(PaymentGroupStatus.Paid);

        (await db.FinancialTransactions.CountAsync(row =>
            row.PaymentId == seed.PaymentId && row.Type == FinancialTransactionType.Sale)).Should().Be(1);
        (await db.AuditLogs.CountAsync(row =>
            row.EntityId == seed.PaymentId.ToString() && row.Action == "TransferConfirmed")).Should().Be(1);

        var order = await db.Orders.AsNoTracking().SingleAsync(row => row.Id == seed.OrderId);
        order.Status.Should().Be(OrderStatus.Paid);
        var vendorOrder = await db.VendorOrders.AsNoTracking().SingleAsync(row => row.Id == seed.VendorOrderId);
        vendorOrder.Status.Should().Be(VendorOrderStatus.Paid);
        (await db.Invoices.CountAsync(row => row.OrderId == seed.OrderId)).Should().Be(1);
    }

    [Fact]
    public async Task Twenty_initiations_with_one_key_create_one_payment()
    {
        var seed = await SeedOrderAsync();

        var attempts = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => InitiateAsync(seed.OrderId, seed.UserId, "init-key-1")));

        attempts.Count(attempt => attempt is not null).Should().Be(20, "a replay of a completed key answers 2xx");
        attempts.Select(attempt => attempt!.PaymentId).Distinct().Should().ContainSingle();

        await using var db = fixture.CreateContext();
        (await db.Payments.CountAsync(row => row.PaymentGroupId == seed.GroupId)).Should().Be(1);
        (await db.IdempotencyRecords.CountAsync(row => row.Scope == "payments.initiate")).Should().Be(1);
    }

    [Fact]
    public async Task A_replayed_webhook_applies_once_and_a_late_capture_is_recorded_not_applied()
    {
        var seed = await SeedOrderAsync();

        var first = await WebhookAsync(seed.PaymentId, "evt-1", "ref-1");
        var second = await WebhookAsync(seed.PaymentId, "evt-1", "ref-1");

        first.Should().BeTrue();
        second.Should().BeTrue();

        await using (var db = fixture.CreateContext())
        {
            (await db.FinancialTransactions.CountAsync(row =>
                row.PaymentId == seed.PaymentId && row.Type == FinancialTransactionType.Sale)).Should().Be(1);
            (await db.Payments.AsNoTracking().SingleAsync(row => row.Id == seed.PaymentId)).Status
                .Should().Be(PaymentStatus.Paid);
            (await db.IdempotencyRecords.CountAsync(row => row.Scope == "webhook.test")).Should().Be(1);
        }

        // A capture that arrives after the order was cancelled is recorded for reconciliation only.
        var late = await SeedOrderAsync();
        await using (var db = fixture.CreateContext())
        {
            await db.Orders.Where(row => row.Id == late.OrderId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Status, OrderStatus.Cancelled));
        }

        (await WebhookAsync(late.PaymentId, "evt-late", "ref-late")).Should().BeTrue();

        await using (var db = fixture.CreateContext())
        {
            (await db.Payments.AsNoTracking().SingleAsync(row => row.Id == late.PaymentId)).Status
                .Should().Be(PaymentStatus.Pending, "late money never flips the state by itself");
            (await db.FinancialTransactions.CountAsync(row =>
                row.PaymentId == late.PaymentId && row.Type == FinancialTransactionType.Adjustment)).Should().Be(1);
            (await db.FinancialTransactions.CountAsync(row =>
                row.PaymentId == late.PaymentId && row.Type == FinancialTransactionType.Sale)).Should().Be(0);
        }
    }

    [Fact]
    public async Task A_paid_order_is_never_expired_and_an_expired_order_cannot_be_paid()
    {
        var paid = await SeedOrderAsync();
        await SaveProofAsync(paid.PaymentId, "BANK-REF-PAID");
        (await ConfirmAsync(paid.PaymentId, paid.UserId, admin: true)).Should().BeNull();

        var stale = await SeedOrderAsync(orderAgeMinutes: 30);
        var expired = await ExpireAsync(Now.AddMinutes(30));
        expired.Should().BeGreaterOrEqualTo(1);

        var paidAttempt = await InitiateAsync(paid.OrderId, paid.UserId, "after-paid");
        paidAttempt.Should().BeNull("a paid order refuses a new payment");

        var expiredAttempt = await InitiateAsync(stale.OrderId, stale.UserId, "after-expired");
        expiredAttempt.Should().BeNull("an expired order refuses a payment");

        await using var db = fixture.CreateContext();
        (await db.Orders.AsNoTracking().SingleAsync(row => row.Id == paid.OrderId)).Status
            .Should().Be(OrderStatus.Paid, "the sweep must leave a paid order alone");
        (await db.Orders.AsNoTracking().SingleAsync(row => row.Id == stale.OrderId)).Status
            .Should().Be(OrderStatus.Cancelled);
        (await db.Payments.AsNoTracking().SingleAsync(row => row.Id == stale.PaymentId)).Status
            .Should().Be(PaymentStatus.Pending);
    }

    [Fact]
    public async Task The_retention_job_resumes_after_an_interrupted_run_and_a_second_run_is_a_no_op()
    {
        await SeedExpiredKeysAsync(5, expired: true);
        await SeedExpiredKeysAsync(1, expired: false);

        // An interrupted run stops between batches: two rows go, three stay.
        (await PurgeAsync(batchSize: 2, maxBatches: 1)).Should().Be(2);

        // The next run continues where the last one stopped.
        (await PurgeAsync(batchSize: 2, maxBatches: 10)).Should().Be(3);

        // A double run deletes nothing more, and the live key survives.
        (await PurgeAsync(batchSize: 2, maxBatches: 10)).Should().Be(0);

        await using var db = fixture.CreateContext();
        (await db.IdempotencyRecords.CountAsync(row => row.Scope == "cleanup.probe")).Should().Be(1);
    }

    [Fact]
    public async Task A_settlement_uses_the_formula_and_one_period_cannot_be_settled_twice()
    {
        var seed = await SeedOrderAsync();

        await using (var db = fixture.CreateContext())
        {
            db.FinancialTransactions.AddRange(
                FinancialTransaction.Record(FinancialTransactionType.Sale, 100m, "EGP", Now,
                    companyId: seed.CompanyId, orderId: seed.OrderId),
                FinancialTransaction.Record(FinancialTransactionType.Commission, -10m, "EGP", Now,
                    companyId: seed.CompanyId, orderId: seed.OrderId),
                FinancialTransaction.Record(FinancialTransactionType.Refund, -5m, "EGP", Now,
                    companyId: seed.CompanyId, orderId: seed.OrderId),
                FinancialTransaction.Record(FinancialTransactionType.Adjustment, 2m, "EGP", Now,
                    companyId: seed.CompanyId, orderId: seed.OrderId));
            await db.SaveChangesAsync();
        }

        var draft = await CreateSettlementAsync(seed.CompanyId, new DateOnly(2026, 12, 13));
        draft.NetPayable.Should().Be(87m, "gross 100 − commission 10 − refund 5 + adjustment 2");

        var again = async () => await CreateSettlementAsync(seed.CompanyId, new DateOnly(2026, 12, 13));
        (await again.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.SettlementPeriodExists);
    }

    [Fact]
    public void A_refund_can_never_exceed_what_is_left_to_refund()
    {
        var refund = () => Refund.Request(
            "RF-1", Guid.NewGuid(), Guid.NewGuid(), 60m, captured: 100m, alreadyRefunded: 50m, "EGP", "damaged", null, Now);

        refund.Should().Throw<BusinessRuleException>()
            .Where(exception => exception.Code == ErrorCodes.RefundExceedsCaptured);
    }

    // ---------------------------------------------------------------- harness

    private async Task<Seed> SeedOrderAsync(int orderAgeMinutes = 0)
    {
        await using var db = fixture.CreateContext();
        var placedAt = Now.AddMinutes(-orderAgeMinutes);

        var companyType = CompanyType.Create(Guid.NewGuid(), $"s8-type-{Guid.NewGuid():N}"[..24], "بائع", "Seller");
        db.CompanyTypes.Add(companyType);

        var company = Company.CreateDraft(
            $"s8-seller-{Guid.NewGuid():N}"[..24], "بائع", "Seller", "بائع", "Seller",
            companyType.Id, $"s8-{Guid.NewGuid():N}@example.com",
            $"+201{Random.Shared.Next(100000000, 999999999)}", null, null, placedAt);
        db.Companies.Add(company);

        var user = UserAccount.Register(
            $"s8-buyer-{Guid.NewGuid():N}@example.com", "hash", "Buyer", "One",
            AccountType.Individual, "en", placedAt);
        db.UserAccounts.Add(user);
        var profile = CustomerProfile.Create(user.Id, "Buyer", "One", placedAt);
        db.CustomerProfiles.Add(profile);

        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("UPDATE companies SET status = 'Approved' WHERE id = {0}", company.Id);

        var order = Order.Create(
            "SS-S8-" + Guid.NewGuid().ToString("N")[..10],
            user.Id,
            profile.Id,
            "EGP", 25m, 0m, 0m, 0m, 25m, null, null, "{}", null, null, null, placedAt);
        db.Orders.Add(order);

        var vendorOrder = VendorOrder.Create(
            order.Id, company.Id, order.OrderNumber + "-V01", "EGP",
            25m, 0m, 0m, 0m, 0m, 25m, 25m, placedAt);
        db.VendorOrders.Add(vendorOrder);

        var group = PaymentGroup.Create("PG-" + order.OrderNumber, order.Id, 25m, "EGP", placedAt);
        db.PaymentGroups.Add(group);
        await db.SaveChangesAsync();

        var payment = Payment.Create(group.Id, PaymentMethod.BankTransfer, 25m, "EGP", placedAt);
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        return new Seed(user.Id, company.Id, order.Id, group.Id, payment.Id, vendorOrder.Id);
    }

    private async Task SaveProofAsync(Guid paymentId, string reference)
    {
        await using var db = fixture.CreateContext();
        var payment = await db.Payments.SingleAsync(row => row.Id == paymentId);
        payment.SubmitTransferProof(reference, DateOnly.FromDateTime(Now.UtcDateTime), 25m, "Bank", null, Now);
        await db.SaveChangesAsync();
    }

    private async Task SeedExpiredKeysAsync(int count, bool expired)
    {
        await using var db = fixture.CreateContext();

        for (var index = 0; index < count; index++)
        {
            var record = IdempotencyRecord.Create(
                "cleanup.probe", $"key-{Guid.NewGuid():N}", "hash", TimeSpan.FromHours(24),
                expired ? Now.AddDays(-2).AddHours(-1) : Now);
            db.IdempotencyRecords.Add(record);
        }

        await db.SaveChangesAsync();
    }

    private async Task<AppException?> ConfirmAsync(Guid paymentId, Guid userId, bool admin)
    {
        await using var provider = BuildProvider(userId, null, admin ? [RoleCodes.Admin] : [RoleCodes.Customer]);

        try
        {
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ConfirmTransferCommand(paymentId));
            return null;
        }
        catch (AppException exception)
        {
            return exception;
        }
    }

    private async Task<PaymentAttemptDto?> InitiateAsync(Guid orderId, Guid userId, string key)
    {
        await using var provider = BuildProvider(userId, null, [RoleCodes.Customer]);
        await using var scope = provider.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        try
        {
            return await mediator.Send(new InitiatePaymentCommand(orderId, null, "BankTransfer", null, key));
        }
        catch (AppException)
        {
            return null;
        }
    }

    private async Task<bool> WebhookAsync(Guid paymentId, string eventId, string reference)
    {
        await using var provider = BuildProvider(Guid.NewGuid(), null, [RoleCodes.Customer]);
        await using var scope = provider.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var body = System.Text.Json.JsonSerializer.Serialize(new
        {
            eventId,
            type = "payment.captured",
            paymentId,
            amount = 25m,
            currency = "EGP",
            providerReference = reference,
        });

        var result = await mediator.Send(new PaymentWebhookCommand("test", "ok", "1", body));
        return result.Received;
    }

    private async Task<int> ExpireAsync(DateTimeOffset now)
    {
        await using var provider = BuildProvider(Guid.NewGuid(), null, [RoleCodes.Customer], now);
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new ExpireUnpaidOrdersCommand(100));
    }

    private async Task<int> PurgeAsync(int batchSize, int maxBatches)
    {
        await using var provider = BuildProvider(Guid.NewGuid(), null, [RoleCodes.Customer]);
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>()
            .Send(new PurgeExpiredIdempotencyCommand(batchSize, maxBatches));
    }

    private async Task<SettlementDto> CreateSettlementAsync(Guid companyId, DateOnly day)
    {
        await using var provider = BuildProvider(Guid.NewGuid(), null, [RoleCodes.Admin]);
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>()
            .Send(new CreateSettlementCommand(companyId, day, day));
    }

    private ServiceProvider BuildProvider(
        Guid userId,
        Guid? companyId,
        string[] roles,
        DateTimeOffset? now = null)
    {
        var clock = now ?? Now;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddScoped(_ => fixture.CreateContext());
        services.AddScoped<IOrderStore, OrderStore>();
        services.AddScoped<IFinanceStore, FinanceStore>();
        services.AddScoped<ICartStore, CartStore>();
        services.AddScoped<IOffersStore, OffersStore>();
        services.AddScoped<IStockStore, StockStore>();
        services.AddScoped<IIdentityStore, IdentityStore>();
        services.AddScoped<ICompanyStore, CompanyStore>();
        services.AddScoped<IAccountStore, AccountStore>();
        services.AddScoped<IFileAssetStore, FileAssetStore>();
        services.AddSingleton<IPaymentWebhookVerifier, AcceptingVerifier>();
        services.AddScoped<ICallerContextAccessor>(_ => new FixedCaller(userId, companyId, roles));
        var fixedClock = new FixedClock(clock);
        services.AddSingleton<TimeProvider>(fixedClock);
        services.AddSingleton<IClock>(new SouqSmart.Tests.S1.TimeProviderClock(fixedClock));

        return services.BuildServiceProvider();
    }

    private sealed record Seed(
        Guid UserId, Guid CompanyId, Guid OrderId, Guid GroupId, Guid PaymentId, Guid VendorOrderId);

    private sealed class AcceptingVerifier : IPaymentWebhookVerifier
    {
        public WebhookVerification Verify(string provider, string? signature, string? timestamp, string body, DateTimeOffset now) =>
            signature == "ok" && provider == "test" ? WebhookVerification.Valid : WebhookVerification.Rejected;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FixedCaller(Guid userId, Guid? companyId, string[] roles) : ICallerContextAccessor
    {
        public CallerContext? Caller { get; } = new(
            userId,
            Guid.NewGuid(),
            roles[0],
            roles,
            Permissions.ForRoles(roles)
                .Concat(companyId is null ? [] : Permissions.ForCompanyContext())
                .ToArray(),
            companyId,
            companyId is null ? null : CompanyMembershipRole.Owner);
    }
}
