using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.API.HostedServices;
using SouqSmart.Application;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Consultations;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S10.Database;

/// <summary>
/// S10 consultation proofs on real PostgreSQL: duplicate serialization by advisory lock, the
/// conditional expiry race, and the real-DI expiry worker using the database clock with failure
/// isolation. Each test asserts the invariant, never which legitimate winner a race produces.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class ConsultationConcurrencyTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    // -----------------------------------------------------------------------------------------
    // Proof 1: duplicate open consultation race
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof1_concurrent_duplicate_open_consultations_create_one_row_and_serialize_by_customer_topic()
    {
        var world = await SeedWorldAsync();

        using var barrier = new Barrier(2);
        var attempts = await Task.WhenAll(
            Task.Run(async () => { barrier.SignalAndWait(); return await CreateAsync(world, "Design"); }),
            Task.Run(async () => { barrier.SignalAndWait(); return await CreateAsync(world, "Design"); }));

        attempts.Count(attempt => attempt.Ok).Should().Be(1, "the (customer, topic) advisory lock serializes creation");
        var winner = attempts.Single(attempt => attempt.Ok).Body!;
        var loser = attempts.Single(attempt => !attempt.Ok);
        loser.Code.Should().Be(ErrorCodes.Conflict);
        loser.Detail.Should().Be(winner.Id.ToString());

        await using var db = fixture.CreateContext();
        var rows = await db.ConsultationRequests.AsNoTracking()
            .Where(row => row.CustomerUserId == world.CustomerUserId && row.Topic == ConsultationTopic.Design)
            .ToListAsync();
        rows.Should().ContainSingle();
        rows[0].Status.Should().Be(ConsultationRequestStatus.Requested);
        (await db.AuditLogs.AsNoTracking()
            .CountAsync(row => row.Action == "ConsultationRequested" && row.EntityId == rows[0].Id.ToString()))
            .Should().Be(1);
        (await db.Notifications.AsNoTracking()
            .CountAsync(row => row.UserId == world.AdminUserId && row.Type == "ConsultationRequested"))
            .Should().Be(1);
    }

    // -----------------------------------------------------------------------------------------
    // Proof 2: expiry versus a concurrent status transition
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof2_expiry_versus_a_concurrent_schedule_has_exactly_one_winner()
    {
        var world = await SeedWorldAsync();
        var created = await CreateAsync(world, "Design");
        created.Ok.Should().BeTrue();
        var requestId = created.Body!.Id;

        // The request is due by database time, not by the fixed application clock.
        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE consultation_requests SET created_at = now() - interval '2 days' WHERE id = {0}", requestId);
        }

        using var barrier = new Barrier(2);
        var expiryTask = Task.Run(async () =>
        {
            await using var db = fixture.CreateContext();
            var store = new ConsultationStore(db);
            await using var transaction = await store.BeginTransactionAsync(CancellationToken.None);
            var dbNow = await store.GetTransactionNowAsync(CancellationToken.None);
            var cutoff = dbNow - new TestConsultationSettings().ExpiryWindow;
            barrier.SignalAndWait();
            var expired = await store.TryExpireRequestAsync(requestId, cutoff, dbNow, CancellationToken.None);
            if (expired)
            {
                await store.AddAuditAsync(
                    AuditLog.Record(
                        "ConsultationExpired",
                        nameof(ConsultationRequest),
                        requestId.ToString(),
                        dbNow,
                        actorRole: "System",
                        data: "{\"status\":\"Expired\",\"note\":null}"),
                    CancellationToken.None);
                await store.AddNotificationAsync(
                    Notification.Create(
                        world.CustomerUserId,
                        "ConsultationExpired",
                        "انتهت صلاحية طلب الاستشارة",
                        "Consultation request expired",
                        "انتهت الصلاحية",
                        "Expired.",
                        dbNow),
                    CancellationToken.None);
                await store.SaveChangesAsync(CancellationToken.None);
            }

            await transaction.CommitAsync(CancellationToken.None);
            return expired;
        });

        var scheduleTask = Task.Run(async () =>
        {
            await using var db = fixture.CreateContext();
            await using var transaction = await db.Database.BeginTransactionAsync();
            barrier.SignalAndWait();
            var affected = await db.ConsultationRequests
                .Where(row => row.Id == requestId && row.Status == ConsultationRequestStatus.Requested)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(row => row.Status, ConsultationRequestStatus.Scheduled)
                    .SetProperty(row => row.ScheduledAt, Now)
                    .SetProperty(row => row.AssignedToUserId, world.ConsultantUserId)
                    .SetProperty(row => row.UpdatedAt, Now));
            await transaction.CommitAsync();
            return affected == 1;
        });

        await Task.WhenAll(expiryTask, scheduleTask);
        var expiredWon = await expiryTask;
        var scheduledWon = await scheduleTask;

        expiredWon.Should().NotBe(scheduledWon, "the conditional update on Requested lets exactly one writer win");

        await using var check = fixture.CreateContext();
        var row = await check.ConsultationRequests.AsNoTracking().SingleAsync(candidate => candidate.Id == requestId);
        if (expiredWon)
        {
            row.Status.Should().Be(ConsultationRequestStatus.Expired);
            row.ScheduledAt.Should().BeNull();
            row.AssignedToUserId.Should().BeNull();
        }
        else
        {
            row.Status.Should().Be(ConsultationRequestStatus.Scheduled);
            row.ScheduledAt.Should().NotBeNull();
            row.AssignedToUserId.Should().Be(world.ConsultantUserId);
        }

        (await check.AuditLogs.AsNoTracking()
            .CountAsync(candidate => candidate.Action == "ConsultationExpired"
                                     && candidate.EntityId == requestId.ToString()))
            .Should().Be(expiredWon ? 1 : 0, "expiry writes its audit only when the conditional update wins");
        (await check.Notifications.AsNoTracking()
            .CountAsync(candidate => candidate.UserId == world.CustomerUserId
                                     && candidate.Type == "ConsultationExpired"))
            .Should().Be(expiredWon ? 1 : 0);
    }

    // -----------------------------------------------------------------------------------------
    // Proof 3: real-DI worker uses the database clock and is idempotent
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof3_the_real_di_expiry_worker_uses_database_time_and_expires_once()
    {
        var world = await SeedWorldAsync();
        var due = await CreateAsync(world, "Design");
        var fresh = await CreateAsync(world, "Installation");
        due.Ok.Should().BeTrue();
        fresh.Ok.Should().BeTrue();
        var dueId = due.Body!.Id;
        var freshId = fresh.Body!.Id;

        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE consultation_requests SET created_at = now() - interval '2 days' WHERE id = {0}", dueId);
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE consultation_requests SET created_at = now() WHERE id = {0}", freshId);
        }

        // A fast application clock (30 days ahead) must not expire the fresh row, because the
        // worker's cutoff comes from SELECT now() in the database.
        await using (var fastProvider = BuildWorkerProvider(Now.AddDays(30)))
        {
            await using (var scope = fastProvider.CreateAsyncScope())
            {
                var store = scope.ServiceProvider.GetRequiredService<IConsultationStore>();
                var dbNow = await store.GetTransactionNowAsync(CancellationToken.None);
                dbNow.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(2));
                Math.Abs((dbNow - Now.AddDays(30)).TotalDays).Should().BeGreaterThan(20);
            }

            var service = fastProvider.GetRequiredService<ConsultationExpiryService>();
            var first = await service.RunOnceAsync(CancellationToken.None);
            first.Expired.Should().BeGreaterThanOrEqualTo(1);
            first.Failures.Should().Be(0);

            await using (var db = fixture.CreateContext())
            {
                (await db.ConsultationRequests.AsNoTracking().SingleAsync(row => row.Id == dueId)).Status
                    .Should().Be(ConsultationRequestStatus.Expired);
                (await db.ConsultationRequests.AsNoTracking().SingleAsync(row => row.Id == freshId)).Status
                    .Should().Be(ConsultationRequestStatus.Requested,
                        "a fast application clock must not expire a request by database time");
                (await db.AuditLogs.AsNoTracking()
                    .CountAsync(row => row.Action == "ConsultationExpired" && row.EntityId == dueId.ToString()))
                    .Should().Be(1);
                (await db.Notifications.AsNoTracking()
                    .CountAsync(row => row.UserId == world.CustomerUserId && row.Type == "ConsultationExpired"))
                    .Should().Be(1);
            }

            var second = await service.RunOnceAsync(CancellationToken.None);
            second.Expired.Should().Be(0, "a retry changes nothing");
            second.Failures.Should().Be(0);

            await using (var db = fixture.CreateContext())
            {
                (await db.AuditLogs.AsNoTracking()
                    .CountAsync(row => row.Action == "ConsultationExpired" && row.EntityId == dueId.ToString()))
                    .Should().Be(1);
                (await db.Notifications.AsNoTracking()
                    .CountAsync(row => row.UserId == world.CustomerUserId && row.Type == "ConsultationExpired"))
                    .Should().Be(1);
            }
        }

        // A slow application clock (30 days behind) still expires another due row because the
        // database clock, not the application clock, decides the cutoff.
        var dueAgain = await CreateAsync(world, "Other");
        dueAgain.Ok.Should().BeTrue();
        var dueAgainId = dueAgain.Body!.Id;
        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE consultation_requests SET created_at = now() - interval '2 days' WHERE id = {0}", dueAgainId);
        }

        await using (var slowProvider = BuildWorkerProvider(Now.AddDays(-30)))
        {
            var service = slowProvider.GetRequiredService<ConsultationExpiryService>();
            var result = await service.RunOnceAsync(CancellationToken.None);
            result.Expired.Should().BeGreaterThanOrEqualTo(1);

            await using var db = fixture.CreateContext();
            (await db.ConsultationRequests.AsNoTracking().SingleAsync(row => row.Id == dueAgainId)).Status
                .Should().Be(ConsultationRequestStatus.Expired);
            (await db.ConsultationRequests.AsNoTracking().SingleAsync(row => row.Id == freshId)).Status
                .Should().Be(ConsultationRequestStatus.Requested);
            (await db.AuditLogs.AsNoTracking()
                .CountAsync(row => row.Action == "ConsultationExpired" && row.EntityId == dueAgainId.ToString()))
                .Should().Be(1);
        }
    }

    // -----------------------------------------------------------------------------------------
    // Proof 4: failure isolation inside the real-DI worker batch
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof4_the_real_di_expiry_worker_isolates_a_bad_row_and_continues_the_batch()
    {
        var world = await SeedWorldAsync();
        var goodA = await CreateAsync(world, "Design");
        var goodB = await CreateAsync(world, "Installation");
        var bad = await CreateAsync(world, "ProductSelection");
        goodA.Ok.Should().BeTrue();
        goodB.Ok.Should().BeTrue();
        bad.Ok.Should().BeTrue();
        var goodAId = goodA.Body!.Id;
        var goodBId = goodB.Body!.Id;
        var badId = bad.Body!.Id;

        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE consultation_requests SET created_at = now() - interval '2 days' WHERE id = ANY({0})",
                new[] { goodAId, goodBId, badId });
            var triggerSql = "CREATE OR REPLACE FUNCTION s10_fail_one_consultation() RETURNS trigger AS $$\n"
                + "BEGIN\n"
                + "    IF OLD.id = '" + badId.ToString() + "' THEN\n"
                + "        RAISE EXCEPTION 'injected expiry failure for test';\n"
                + "    END IF;\n"
                + "    RETURN NEW;\n"
                + "END;\n"
                + "$$ LANGUAGE plpgsql;\n"
                + "CREATE TRIGGER s10_fail_one_consultation_trigger BEFORE UPDATE ON consultation_requests\n"
                + "FOR EACH ROW EXECUTE FUNCTION s10_fail_one_consultation();";
            await db.Database.ExecuteSqlRawAsync(triggerSql);
        }

        try
        {
            await using var provider = BuildWorkerProvider(Now);
            var service = provider.GetRequiredService<ConsultationExpiryService>();

            var first = await service.RunOnceAsync(CancellationToken.None);
            first.Expired.Should().Be(2, "both good due rows expire past the failing one");
            first.Failures.Should().BeGreaterThanOrEqualTo(1);

            await using (var db = fixture.CreateContext())
            {
                (await db.ConsultationRequests.AsNoTracking().SingleAsync(row => row.Id == goodAId)).Status
                    .Should().Be(ConsultationRequestStatus.Expired);
                (await db.ConsultationRequests.AsNoTracking().SingleAsync(row => row.Id == goodBId)).Status
                    .Should().Be(ConsultationRequestStatus.Expired);
                (await db.ConsultationRequests.AsNoTracking().SingleAsync(row => row.Id == badId)).Status
                    .Should().Be(ConsultationRequestStatus.Requested, "the failing row is rolled back for the next run");
                (await db.AuditLogs.AsNoTracking()
                    .CountAsync(row => row.Action == "ConsultationExpired" && row.EntityId == badId.ToString()))
                    .Should().Be(0);
            }

            var second = await service.RunOnceAsync(CancellationToken.None);
            second.Expired.Should().Be(0);
            second.Failures.Should().BeGreaterThanOrEqualTo(1);
        }
        finally
        {
            await using var db = fixture.CreateContext();
            await db.Database.ExecuteSqlRawAsync(
                "DROP TRIGGER IF EXISTS s10_fail_one_consultation_trigger ON consultation_requests; "
                + "DROP FUNCTION IF EXISTS s10_fail_one_consultation();");
        }

        await using (var provider = BuildWorkerProvider(Now))
        {
            var service = provider.GetRequiredService<ConsultationExpiryService>();
            var recovered = await service.RunOnceAsync(CancellationToken.None);
            recovered.Expired.Should().Be(1, "the bad row is retried once the failure is removed");
            recovered.Failures.Should().Be(0);

            var noop = await service.RunOnceAsync(CancellationToken.None);
            noop.Expired.Should().Be(0);
            noop.Failures.Should().Be(0);
        }

        await using var check = fixture.CreateContext();
        (await check.ConsultationRequests.AsNoTracking().SingleAsync(row => row.Id == badId)).Status
            .Should().Be(ConsultationRequestStatus.Expired);
        (await check.AuditLogs.AsNoTracking()
            .CountAsync(row => row.Action == "ConsultationExpired" && row.EntityId == badId.ToString()))
            .Should().Be(1);
    }

    // -----------------------------------------------------------------------------------------
    // Harness
    // -----------------------------------------------------------------------------------------

    private ServiceCollection CreateServices(Guid userId, DateTimeOffset now, string role)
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
        services.AddScoped<IQuotationStore, QuotationStore>();
        services.AddScoped<IAccountStore, AccountStore>();
        services.AddScoped<IInstallationStore, InstallationStore>();
        services.AddScoped<IConsultationStore, ConsultationStore>();
        services.AddScoped<IFileAssetStore, FileAssetStore>();
        services.AddSingleton<ICallerContextAccessor>(_ => new S10Caller(userId, role));
        var fixedClock = new FixedClock(now);
        services.AddSingleton<TimeProvider>(fixedClock);
        services.AddSingleton<IClock>(new SouqSmart.Tests.S1.TimeProviderClock(fixedClock));
        services.AddSingleton<IInstallationSettings>(new TestInstallationSettings());
        services.AddSingleton<IConsultationSettings>(new TestConsultationSettings());
        return services;
    }

    private ServiceProvider BuildProvider(Guid userId, DateTimeOffset now, string role) =>
        CreateServices(userId, now, role).BuildServiceProvider();

    private ServiceProvider BuildWorkerProvider(DateTimeOffset appNow)
    {
        var services = CreateServices(Guid.NewGuid(), appNow, RoleCodes.Customer);
        services.Configure<ConsultationExpiryOptions>(options =>
        {
            options.Enabled = true;
            options.BatchSize = 200;
        });
        services.AddSingleton<ConsultationExpiryService>();
        return services.BuildServiceProvider();
    }

    private async Task<World> SeedWorldAsync()
    {
        await using var db = fixture.CreateContext();
        var tag = Guid.NewGuid().ToString("N");

        var customer = UserAccount.Register(
            $"s10-db-customer-{tag}@example.com", "hash", "Customer", "One",
            AccountType.Individual, "en", Now);
        db.UserAccounts.Add(customer);
        var profile = CustomerProfile.Create(customer.Id, "Customer", "One", Now);
        db.CustomerProfiles.Add(profile);

        var consultant = UserAccount.Register(
            $"s10-db-consultant-{tag}@example.com", "hash", "Consultant", "One",
            AccountType.Individual, "en", Now);
        db.UserAccounts.Add(consultant);

        var admin = UserAccount.Register(
            $"s10-db-admin-{tag}@example.com", "hash", "Admin", "One",
            AccountType.Individual, "en", Now);
        db.UserAccounts.Add(admin);
        db.UserRoles.Add(UserRole.Assign(admin.Id, RolesSeed.IdFor(RoleCodes.Admin), Now));

        await db.SaveChangesAsync();
        return new World(customer.Id, profile.Id, consultant.Id, admin.Id);
    }

    private async Task<CreateAttempt> CreateAsync(World world, string topic)
    {
        try
        {
            await using var provider = BuildProvider(world.CustomerUserId, Now, RoleCodes.Customer);
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var detail = await mediator.Send(new CreateConsultationCommand(
                topic,
                "Please advise on the living room design.",
                "Phone",
                [new ConsultationSlotInput(DateOnly.FromDateTime(Now.AddDays(2).UtcDateTime), new TimeOnly(10, 0), new TimeOnly(11, 0))],
                new ConsultationContactInput("Customer", "+201234567890"),
                null));
            return new CreateAttempt(true, detail, null, null);
        }
        catch (AppException exception)
        {
            return new CreateAttempt(false, null, exception.Code, exception.Detail);
        }
        catch (Exception exception)
        {
            return new CreateAttempt(false, null, "UNEXPECTED", exception.ToString());
        }
    }

    private sealed record World(
        Guid CustomerUserId,
        Guid CustomerProfileId,
        Guid ConsultantUserId,
        Guid AdminUserId);

    private sealed record CreateAttempt(bool Ok, ConsultationDetailDto? Body, string? Code, string? Detail);

    private sealed class TestInstallationSettings : IInstallationSettings
    {
        public int WorkingHoursStartUtc => 8;
        public int WorkingHoursEndUtc => 20;
        public int SlotCapacityPerWindow => 1;
        public int DuplicateRescheduleWindowSeconds => 60;
    }

    private sealed class TestConsultationSettings : IConsultationSettings
    {
        public bool IsChannelEnabled(ConsultationChannel channel) => channel == ConsultationChannel.Phone;
        public bool PaidConsultationEnabled => false;
        public bool PricingApproved => false;
        public TimeSpan DuplicateWindow => TimeSpan.FromMinutes(5);
        public TimeSpan ExpiryWindow => TimeSpan.FromMinutes(1440);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class S10Caller(Guid userId, string role) : ICallerContextAccessor
    {
        public CallerContext? Caller { get; } = Build(userId, role);

        private static CallerContext Build(Guid userId, string role) => role switch
        {
            RoleCodes.Admin => new CallerContext(
                userId, Guid.NewGuid(), RoleCodes.Admin, [RoleCodes.Admin],
                Permissions.ForRoles([RoleCodes.Admin]), null, null),
            RoleCodes.ServiceProvider => new CallerContext(
                userId, Guid.NewGuid(), RoleCodes.ServiceProvider, [RoleCodes.ServiceProvider],
                Permissions.ForRoles([RoleCodes.ServiceProvider]), null, null),
            _ => new CallerContext(
                userId, Guid.NewGuid(), RoleCodes.Customer, [RoleCodes.Customer],
                Permissions.ForRoles([RoleCodes.Customer]), null, null),
        };
    }
}
