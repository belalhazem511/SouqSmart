using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SouqSmart.Application;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Installations;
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
/// S10 installation proofs on real PostgreSQL: real handlers through the real MediatR pipeline,
/// real EF stores, real transactions and the real partial unique index/advisory locks.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class InstallationConcurrencyTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    // -----------------------------------------------------------------------------------------
    // Proof 1: duplicate open request race + partial unique index backstop
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof1_concurrent_duplicate_open_installation_requests_create_one_row_and_return_it()
    {
        var world = await SeedWorldAsync();
        var window = Window(Now.AddDays(2));

        using var barrier = new Barrier(2);
        var attempts = await Task.WhenAll(
            Task.Run(async () => { barrier.SignalAndWait(); return await CreateAsync(world, [world.ItemAId], window); }),
            Task.Run(async () => { barrier.SignalAndWait(); return await CreateAsync(world, [world.ItemAId], window); }));

        attempts.Should().OnlyContain(attempt => attempt.Ok, "the serialized duplicate returns the existing request");
        attempts.Select(attempt => attempt.Result!.Detail.Id).Distinct().Should().ContainSingle();
        attempts.Select(attempt => attempt.Result!.Created).Should().ContainSingle(created => created);

        var requestId = attempts[0].Result!.Detail.Id;
        await using var db = fixture.CreateContext();
        (await db.InstallationRequests.AsNoTracking()
            .CountAsync(row => row.CustomerUserId == world.CustomerUserId && row.OpenItemSetKey == OpenKey(world.ItemAId)))
            .Should().Be(1);
        (await db.AuditLogs.AsNoTracking()
            .CountAsync(row => row.Action == "InstallationRequested" && row.EntityId == requestId.ToString()))
            .Should().Be(1);
        (await db.Notifications.AsNoTracking()
            .CountAsync(row => row.UserId == world.AdminUserId && row.Type == "InstallationRequested"))
            .Should().Be(1);
    }

    [Fact]
    public async Task Proof1_the_partial_unique_index_is_the_final_guard_for_one_open_request_per_item_set()
    {
        var world = await SeedWorldAsync();
        var created = await CreateAsync(world, [world.ItemAId], Window(Now.AddDays(2)));
        created.Ok.Should().BeTrue();
        var openKey = OpenKey(world.ItemAId);

        await using (var db = fixture.CreateContext())
        {
            db.InstallationRequests.Add(RawRequest(world, openKey, $"IR-DUP-{Guid.NewGuid():N}"[..24]));
            var act = async () => await db.SaveChangesAsync();

            var exception = await act.Should().ThrowAsync<BusinessRuleException>(
                "the partial unique index rejects a second open request for the same item set");
            exception.Which.Code.Should().Be(ErrorCodes.Conflict);
        }

        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE installation_requests SET status = 'Completed' WHERE id = {0}",
                created.Result!.Detail.Id);
        }

        await using (var db = fixture.CreateContext())
        {
            db.InstallationRequests.Add(RawRequest(world, openKey, $"IR-DUP-{Guid.NewGuid():N}"[..24]));
            await db.SaveChangesAsync();
        }

        await using var check = fixture.CreateContext();
        (await check.InstallationRequests.AsNoTracking()
            .CountAsync(row => row.CustomerUserId == world.CustomerUserId && row.OpenItemSetKey == openKey))
            .Should().Be(2);
        (await check.InstallationRequests.AsNoTracking()
            .CountAsync(row => row.CustomerUserId == world.CustomerUserId
                               && row.OpenItemSetKey == openKey
                               && (row.Status == InstallationRequestStatus.Requested
                                   || row.Status == InstallationRequestStatus.Assigned
                                   || row.Status == InstallationRequestStatus.Scheduled
                                   || row.Status == InstallationRequestStatus.InProgress)))
            .Should().Be(1, "only the open statuses fall under the filtered unique index");
    }

    // -----------------------------------------------------------------------------------------
    // Proof 2: provider schedule capacity under concurrent assign / reschedule
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof2_concurrent_assignments_to_the_same_provider_and_slot_book_at_most_capacity()
    {
        var world = await SeedWorldAsync();
        var window = Window(Now.AddDays(2));
        var requestA = await CreateAsync(world, [world.ItemAId], window);
        var requestB = await CreateAsync(world, [world.ItemBId], window);
        requestA.Ok.Should().BeTrue();
        requestB.Ok.Should().BeTrue();

        using var barrier = new Barrier(2);
        var attempts = await Task.WhenAll(
            Task.Run(async () => { barrier.SignalAndWait(); return await AssignAsync(world, requestA.Result!.Detail.Id); }),
            Task.Run(async () => { barrier.SignalAndWait(); return await AssignAsync(world, requestB.Result!.Detail.Id); }));

        attempts.Count(attempt => attempt.Ok).Should().Be(1, "the provider schedule advisory lock serializes capacity checks");
        attempts.Single(attempt => !attempt.Ok).Code.Should().Be(ErrorCodes.AppointmentSlotUnavailable);

        await using var db = fixture.CreateContext();
        var appointments = await db.InstallationAppointments.AsNoTracking()
            .Where(row => row.ServiceProviderId == world.ProviderId
                          && row.Status != InstallationAppointmentStatus.Cancelled
                          && row.Status != InstallationAppointmentStatus.Rescheduled
                          && row.Status != InstallationAppointmentStatus.Failed)
            .ToListAsync();
        appointments.Should().ContainSingle();
        appointments[0].ScheduledStart.Should().Be(window.StartUtc);
        appointments[0].ScheduledEnd.Should().Be(window.EndUtc);

        var requests = await db.InstallationRequests.AsNoTracking()
            .Where(row => row.Id == requestA.Result!.Detail.Id || row.Id == requestB.Result!.Detail.Id)
            .ToListAsync();
        requests.Count(row => row.Status == InstallationRequestStatus.Scheduled).Should().Be(1);
        requests.Count(row => row.Status == InstallationRequestStatus.Requested).Should().Be(1);
    }

    [Fact]
    public async Task Proof2_concurrent_reschedules_to_one_provider_slot_cannot_overbook()
    {
        var world = await SeedWorldAsync();
        var requestA = await CreateAsync(world, [world.ItemAId], Window(Now.AddDays(2), 9, 11));
        var requestB = await CreateAsync(world, [world.ItemBId], Window(Now.AddDays(2), 13, 15));
        requestA.Ok.Should().BeTrue();
        requestB.Ok.Should().BeTrue();

        var firstStart = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        var secondStart = new DateTimeOffset(2026, 12, 20, 13, 0, 0, TimeSpan.Zero);
        (await AssignAsync(world, requestA.Result!.Detail.Id, start: firstStart, end: firstStart.AddHours(2)))
            .Ok.Should().BeTrue();
        (await AssignAsync(world, requestB.Result!.Detail.Id, start: secondStart, end: secondStart.AddHours(2)))
            .Ok.Should().BeTrue();

        var target = Window(Now.AddDays(3), 10, 12);
        using var barrier = new Barrier(2);
        var attempts = await Task.WhenAll(
            Task.Run(async () =>
            {
                barrier.SignalAndWait();
                return await RescheduleAsync(world, requestA.Result!.Detail.Id, target);
            }),
            Task.Run(async () =>
            {
                barrier.SignalAndWait();
                return await RescheduleAsync(world, requestB.Result!.Detail.Id, target);
            }));

        attempts.Count(attempt => attempt.Ok).Should().Be(1);
        attempts.Single(attempt => !attempt.Ok).Code.Should().Be(ErrorCodes.AppointmentSlotUnavailable);

        await using var db = fixture.CreateContext();
        var targetAppointments = await db.InstallationAppointments.AsNoTracking()
            .Where(row => row.ServiceProviderId == world.ProviderId && row.ScheduledStart == target.StartUtc)
            .ToListAsync();
        targetAppointments.Should().ContainSingle();
        targetAppointments[0].Status.Should().Be(InstallationAppointmentStatus.Requested);

        var loserId = attempts[0].Ok ? requestB.Result!.Detail.Id : requestA.Result!.Detail.Id;
        var loser = await db.InstallationRequests.AsNoTracking()
            .SingleAsync(row => row.Id == loserId);
        loser.Status.Should().Be(InstallationRequestStatus.Scheduled, "the losing reschedule writes nothing");
    }

    // -----------------------------------------------------------------------------------------
    // Proof 3: conditional appointment/request transitions under concurrency
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof3_concurrent_provider_start_has_one_winner_only()
    {
        var world = await SeedWorldAsync();
        var request = await CreateAsync(world, [world.ItemAId], Window(Now.AddDays(2)));
        (await AssignAsync(world, request.Result!.Detail.Id)).Ok.Should().BeTrue();

        // The barrier sits inside the store just before the request row lock, so both handlers
        // hold an open transaction at the same point. With FOR UPDATE one blocks and loses; without
        // it both read Scheduled and both would win.
        using var barrier = new Barrier(2);
        var attempts = await Task.WhenAll(
            Task.Run(async () => await StartAsync(world, request.Result!.Detail.Id, barrier)),
            Task.Run(async () => await StartAsync(world, request.Result!.Detail.Id, barrier)));

        attempts.Count(attempt => attempt.Ok).Should().Be(1);
        attempts.Single(attempt => !attempt.Ok).Code.Should().Be(ErrorCodes.IllegalStateTransition);

        await using var db = fixture.CreateContext();
        (await db.InstallationRequests.AsNoTracking().SingleAsync(row => row.Id == request.Result!.Detail.Id)).Status
            .Should().Be(InstallationRequestStatus.InProgress);
        var latest = await db.InstallationAppointments.AsNoTracking()
            .Where(row => row.InstallationRequestId == request.Result!.Detail.Id)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .FirstAsync();
        latest.Status.Should().Be(InstallationAppointmentStatus.InProgress);
        (await db.AuditLogs.AsNoTracking()
            .CountAsync(row => row.Action == "InstallationStarted" && row.EntityId == request.Result!.Detail.Id.ToString()))
            .Should().Be(1);
    }

    [Fact]
    public async Task Proof3_reschedule_versus_provider_start_keeps_request_and_appointment_consistent()
    {
        var world = await SeedWorldAsync();
        var request = await CreateAsync(world, [world.ItemAId], Window(Now.AddDays(2)));
        var assigned = await AssignAsync(world, request.Result!.Detail.Id);
        assigned.Ok.Should().BeTrue();
        var originalAppointmentId = assigned.Body!.Appointments.Single().Id;
        var newWindow = Window(Now.AddDays(3), 10, 12);

        using var barrier = new Barrier(2);
        var rescheduleTask = Task.Run(async () =>
        {
            barrier.SignalAndWait();
            return await RescheduleAsync(world, request.Result!.Detail.Id, newWindow);
        });
        var startTask = Task.Run(async () =>
        {
            barrier.SignalAndWait();
            return await StartAsync(world, request.Result!.Detail.Id);
        });
        await Task.WhenAll(rescheduleTask, startTask);
        var reschedule = await rescheduleTask;
        var start = await startTask;

        reschedule.Ok.Should().BeTrue("the free slot can always be rescheduled after the row lock is released");
        await using var db = fixture.CreateContext();
        var row = await db.InstallationRequests.AsNoTracking().SingleAsync(candidate => candidate.Id == request.Result!.Detail.Id);
        row.Status.Should().Be(InstallationRequestStatus.Assigned);
        row.ScheduledAt.Should().BeNull();
        var startAudits = await db.AuditLogs.AsNoTracking().CountAsync(candidate =>
            candidate.Action == "InstallationStarted" && candidate.EntityId == row.Id.ToString());
        startAudits.Should().Be(start.Ok ? 1 : 0,
            "start either lost the request lock or ran first and was then rescheduled back to Assigned");

        var appointments = await db.InstallationAppointments.AsNoTracking()
            .Where(candidate => candidate.InstallationRequestId == row.Id)
            .OrderBy(candidate => candidate.CreatedAt)
            .ThenBy(candidate => candidate.Id)
            .ToListAsync();
        appointments.Should().HaveCount(2);
        var original = appointments.Single(candidate => candidate.Id == originalAppointmentId);
        original.Status.Should().Be(InstallationAppointmentStatus.Rescheduled);
        var rescheduled = appointments.Single(candidate => candidate.Id != originalAppointmentId);
        rescheduled.Status.Should().Be(InstallationAppointmentStatus.Requested);
        rescheduled.RescheduledFromId.Should().Be(originalAppointmentId);
        rescheduled.ScheduledStart.Should().Be(newWindow.StartUtc);
        rescheduled.ScheduledEnd.Should().Be(newWindow.EndUtc);
    }

    [Fact]
    public async Task Proof3_provider_complete_versus_fail_has_one_winner_and_leaves_a_consistent_pair()
    {
        var world = await SeedWorldAsync();
        var request = await CreateAsync(world, [world.ItemAId], Window(Now.AddDays(2)));
        (await AssignAsync(world, request.Result!.Detail.Id)).Ok.Should().BeTrue();
        (await StartAsync(world, request.Result!.Detail.Id)).Ok.Should().BeTrue();

        using var barrier = new Barrier(2);
        var completeTask = Task.Run(async () =>
        {
            barrier.SignalAndWait();
            return await CompleteAsync(world, request.Result!.Detail.Id);
        });
        var failTask = Task.Run(async () =>
        {
            barrier.SignalAndWait();
            return await FailAsync(world, request.Result!.Detail.Id, "Customer door was locked");
        });
        await Task.WhenAll(completeTask, failTask);
        var complete = await completeTask;
        var fail = await failTask;

        complete.Ok.Should().NotBe(fail.Ok, "both transitions require InProgress on the request and latest appointment");
        var completeWon = complete.Ok;
        if (!completeWon)
        {
            complete.Code.Should().Be(ErrorCodes.IllegalStateTransition);
            fail.Ok.Should().BeTrue();
        }
        else
        {
            fail.Code.Should().Be(ErrorCodes.IllegalStateTransition);
        }

        await using var db = fixture.CreateContext();
        var row = await db.InstallationRequests.AsNoTracking().SingleAsync(candidate => candidate.Id == request.Result!.Detail.Id);
        var latest = await db.InstallationAppointments.AsNoTracking()
            .Where(candidate => candidate.InstallationRequestId == row.Id)
            .OrderByDescending(candidate => candidate.CreatedAt)
            .ThenByDescending(candidate => candidate.Id)
            .FirstAsync();
        var evidenceAudits = await db.AuditLogs.AsNoTracking().CountAsync(candidate =>
            candidate.Action == "InstallationEvidenceRecorded" && candidate.EntityId == row.Id.ToString());
        var failureAudits = await db.AuditLogs.AsNoTracking().CountAsync(candidate =>
            candidate.Action == "InstallationFailed" && candidate.EntityId == row.Id.ToString());

        if (completeWon)
        {
            row.Status.Should().Be(InstallationRequestStatus.InProgress);
            latest.Status.Should().Be(InstallationAppointmentStatus.Completed);
            latest.EvidenceFileId.Should().Be(world.EvidenceFileId);
            evidenceAudits.Should().Be(1);
            failureAudits.Should().Be(0);
        }
        else
        {
            row.Status.Should().Be(InstallationRequestStatus.Failed);
            latest.Status.Should().Be(InstallationAppointmentStatus.Failed);
            latest.EvidenceFileId.Should().BeNull();
            evidenceAudits.Should().Be(0);
            failureAudits.Should().Be(1);
        }
    }

    // -----------------------------------------------------------------------------------------
    // Proof 4: customer confirmation idempotency and single rating increment
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof4_concurrent_customer_confirms_complete_once_and_increment_provider_rating_once()
    {
        var world = await SeedWorldAsync();
        var request = await CreateAsync(world, [world.ItemAId], Window(Now.AddDays(2)));
        (await AssignAsync(world, request.Result!.Detail.Id)).Ok.Should().BeTrue();
        (await StartAsync(world, request.Result!.Detail.Id)).Ok.Should().BeTrue();
        (await CompleteAsync(world, request.Result!.Detail.Id)).Ok.Should().BeTrue();

        using var barrier = new Barrier(2);
        var attempts = await Task.WhenAll(
            Task.Run(async () =>
            {
                barrier.SignalAndWait();
                return await ConfirmAsync(world, request.Result!.Detail.Id, satisfied: true, rating: 5);
            }),
            Task.Run(async () =>
            {
                barrier.SignalAndWait();
                return await ConfirmAsync(world, request.Result!.Detail.Id, satisfied: true, rating: 5);
            }));

        attempts.Should().OnlyContain(attempt => attempt.Ok, "a repeat satisfaction confirmation is idempotent");
        attempts.Select(attempt => attempt.Body!.Status).Should().OnlyContain(status => status == "Completed");

        await using var db = fixture.CreateContext();
        var row = await db.InstallationRequests.AsNoTracking().SingleAsync(candidate => candidate.Id == request.Result!.Detail.Id);
        row.Status.Should().Be(InstallationRequestStatus.Completed);
        row.Rating.Should().Be(5);

        var provider = await db.ServiceProviders.AsNoTracking().SingleAsync(candidate => candidate.Id == world.ProviderId);
        provider.RatingCount.Should().Be(1, "only the winning confirmation records the rating");
        provider.RatingAverage.Should().Be(5m);

        var latest = await db.InstallationAppointments.AsNoTracking()
            .Where(candidate => candidate.InstallationRequestId == row.Id)
            .OrderByDescending(candidate => candidate.CreatedAt)
            .ThenByDescending(candidate => candidate.Id)
            .FirstAsync();
        latest.Status.Should().Be(InstallationAppointmentStatus.Completed);

        (await db.AuditLogs.AsNoTracking()
            .CountAsync(candidate => candidate.Action == "InstallationConfirmed" && candidate.EntityId == row.Id.ToString()))
            .Should().Be(1);
        (await db.Notifications.AsNoTracking()
            .CountAsync(candidate => candidate.UserId == world.ProviderUserId && candidate.Type == "InstallationConfirmed"))
            .Should().Be(1);

        // A third sequential satisfaction confirmation is still a no-op; a dissatisfaction after
        // completion is refused instead of reopening the request.
        (await ConfirmAsync(world, row.Id, satisfied: true, rating: 4)).Ok.Should().BeTrue();
        await using (var check = fixture.CreateContext())
        {
            (await check.ServiceProviders.AsNoTracking().SingleAsync(candidate => candidate.Id == world.ProviderId))
                .RatingCount.Should().Be(1);
        }

        var reopen = await ConfirmAsync(world, row.Id, satisfied: false, rating: null);
        reopen.Ok.Should().BeFalse();
        reopen.Code.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task Proof4_customer_confirmation_without_provider_evidence_is_refused_and_writes_nothing()
    {
        var world = await SeedWorldAsync();
        var request = await CreateAsync(world, [world.ItemAId], Window(Now.AddDays(2)));
        (await AssignAsync(world, request.Result!.Detail.Id)).Ok.Should().BeTrue();
        (await StartAsync(world, request.Result!.Detail.Id)).Ok.Should().BeTrue();

        var confirm = await ConfirmAsync(world, request.Result!.Detail.Id, satisfied: true, rating: 5);
        confirm.Ok.Should().BeFalse();
        confirm.Code.Should().Be(ErrorCodes.InstallationCompletionEvidenceRequired);

        await using var db = fixture.CreateContext();
        var row = await db.InstallationRequests.AsNoTracking().SingleAsync(candidate => candidate.Id == request.Result!.Detail.Id);
        row.Status.Should().Be(InstallationRequestStatus.InProgress);
        row.CompletedAt.Should().BeNull();
        row.Rating.Should().BeNull();
        (await db.ServiceProviders.AsNoTracking().SingleAsync(candidate => candidate.Id == world.ProviderId))
            .RatingCount.Should().Be(0);
    }

    // -----------------------------------------------------------------------------------------
    // Slot capacity: only active appointments count; terminal rows never block a future window
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Slot_capacity_ignores_terminal_statuses_and_never_blocks_a_future_window()
    {
        var world = await SeedWorldAsync();
        var window = Window(Now.AddDays(2));

        await using (var db = fixture.CreateContext())
        {
            foreach (var status in new[]
                     {
                         InstallationAppointmentStatus.Completed,
                         InstallationAppointmentStatus.Failed,
                         InstallationAppointmentStatus.Cancelled,
                         InstallationAppointmentStatus.Rescheduled,
                     })
            {
                var tag = Guid.NewGuid().ToString("N")[..12];
                var raw = RawRequest(world, $"terminal-{status}-{tag}", $"IR-{tag}");
                db.InstallationRequests.Add(raw);
                db.InstallationAppointments.Add(InstallationAppointment.Create(
                    raw.Id,
                    world.ProviderId,
                    window.StartUtc,
                    window.EndUtc,
                    status,
                    Now));
            }

            await db.SaveChangesAsync();
        }

        var request = await CreateAsync(world, [world.ItemAId], window);
        request.Ok.Should().BeTrue();
        var assign = await AssignAsync(world, request.Result!.Detail.Id);
        assign.Ok.Should().BeTrue("Completed, Failed, Cancelled and Rescheduled appointments never occupy a future window");

        // One active (Scheduled) appointment in the same window does block the next assignment.
        var second = await CreateAsync(world, [world.ItemBId], window);
        second.Ok.Should().BeTrue();
        var blocked = await AssignAsync(world, second.Result!.Detail.Id);
        blocked.Ok.Should().BeFalse();
        blocked.Code.Should().Be(ErrorCodes.AppointmentSlotUnavailable);
    }

    // -----------------------------------------------------------------------------------------
    // Proof 5: database clock is the decision time
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof5_the_store_transaction_clock_reads_the_database_not_the_application_clock()
    {
        var world = await SeedWorldAsync();
        var staticClock = Now.AddYears(-5);
        await using var provider = BuildProvider(world.CustomerUserId, staticClock, RoleCodes.Customer);
        await using var scope = provider.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IInstallationStore>();

        var dbNow = await store.GetTransactionNowAsync(CancellationToken.None);

        dbNow.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(2));
        Math.Abs((dbNow - staticClock).TotalDays).Should().BeGreaterThan(300,
            "the application clock is years behind and must not decide the timestamp");
    }

    // -----------------------------------------------------------------------------------------
    // Harness
    // -----------------------------------------------------------------------------------------

    private ServiceProvider BuildProvider(Guid userId, DateTimeOffset now, string role, Barrier? lockBarrier = null)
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
        services.AddScoped<IInstallationStore>(provider =>
        {
            var inner = new InstallationStore(provider.GetRequiredService<SouqSmartDbContext>());
            return lockBarrier is null ? inner : new BarrierInstallationStore(inner, lockBarrier);
        });
        services.AddScoped<IConsultationStore, ConsultationStore>();
        services.AddScoped<IFileAssetStore, FileAssetStore>();
        services.AddSingleton<ICallerContextAccessor>(_ => new S10Caller(userId, role));
        var fixedClock = new FixedClock(now);
        services.AddSingleton<TimeProvider>(fixedClock);
        services.AddSingleton<IClock>(new SouqSmart.Tests.S1.TimeProviderClock(fixedClock));
        services.AddSingleton<IInstallationSettings>(new TestInstallationSettings());
        services.AddSingleton<IConsultationSettings>(new TestConsultationSettings());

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

        var companyType = CompanyType.Create(Guid.NewGuid(), $"s10-type-{tag}"[..20], "بائع", "Seller");
        db.CompanyTypes.Add(companyType);
        var company = Company.CreateDraft(
            $"s10-co-{tag}"[..24], "بائع", $"Seller {tag[..8]}", "بائع", $"Seller {tag[..8]}",
            companyType.Id, $"s10-co-{tag}@example.com", "+201000000001", null, null, Now);
        db.Companies.Add(company);

        var providerUser = UserAccount.Register(
            $"s10-db-provider-{tag}@example.com", "hash", "Provider", "One",
            AccountType.Individual, "en", Now);
        db.UserAccounts.Add(providerUser);
        var provider = SouqSmart.Domain.Entities.ServiceProvider.Create(
            "مزود تركيب", $"Provider {tag[..8]}", ServiceProviderType.Independent, null,
            $"s10-provider-{tag}@example.com", "+201111111111", "[\"Cairo\"]",
            Now, providerUser.Id, verified: true, status: ServiceProviderStatus.Approved);
        db.ServiceProviders.Add(provider);

        var admin = UserAccount.Register(
            $"s10-db-admin-{tag}@example.com", "hash", "Admin", "One",
            AccountType.Individual, "en", Now);
        db.UserAccounts.Add(admin);
        db.UserRoles.Add(UserRole.Assign(admin.Id, RolesSeed.IdFor(RoleCodes.Admin), Now));

        var order = Order.Create(
            $"SS10-{tag}"[..16], customer.Id, profile.Id, "EGP",
            200m, 0m, 0m, 10m, 210m, null, null, "{}", null, null, null, Now);
        var vendorOrder = VendorOrder.Create(
            order.Id, company.Id, $"VO10-{tag}"[..16], "EGP",
            200m, 0m, 0m, 10m, 0m, 200m, 210m, Now);
        vendorOrder.SetStatus(VendorOrderStatus.Delivered, Now);

        var itemA = OrderItem.Create(
            order.Id, vendorOrder.Id, null, null, null,
            "منتج تركيب", "Installed appliance", "نسخة افتراضية", "Default variant",
            $"SKU-A-{tag}"[..20], "{}", 100m, 1, 0m, null, 0m, null, 0m, 100m, "EGP");
        var itemB = OrderItem.Create(
            order.Id, vendorOrder.Id, null, null, null,
            "منتج تركيب ثان", "Installed appliance 2", "نسخة افتراضية", "Default variant",
            $"SKU-B-{tag}"[..20], "{}", 100m, 1, 0m, null, 0m, null, 0m, 100m, "EGP");

        var evidence = FileAsset.Declare(
            providerUser.Id, "InstallationEvidence", "evidence.jpg", "image/jpeg", 1024, Now);

        db.Orders.Add(order);
        db.VendorOrders.Add(vendorOrder);
        db.OrderItems.AddRange(itemA, itemB);
        db.FileAssets.Add(evidence);
        await db.SaveChangesAsync();

        return new World(
            customer.Id, profile.Id, company.Id,
            provider.Id, providerUser.Id, admin.Id,
            order.Id, itemA.Id, itemB.Id, evidence.Id);
    }

    private async Task<CreateAttempt> CreateAsync(
        World world,
        IReadOnlyList<Guid> itemIds,
        PreferredWindowInput window)
    {
        try
        {
            await using var provider = BuildProvider(world.CustomerUserId, Now, RoleCodes.Customer);
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var result = await mediator.Send(new CreateInstallationCommand(
                world.OrderId,
                itemIds,
                null,
                new InstallationInlineAddressInput(
                    "Home", "Customer", "+201234567890", "Cairo", "Cairo",
                    null, "1 Test Street", null, null, null, null, null),
                [window],
                new InstallationContactInput("Customer", "+201234567890"),
                "Ring the bell",
                "Gate code 12"));
            return new CreateAttempt(true, result, null, null);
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

    private async Task<InstallationAttempt> AssignAsync(
        World world,
        Guid requestId,
        DateTimeOffset? start = null,
        DateTimeOffset? end = null)
    {
        try
        {
            await using var provider = BuildProvider(world.AdminUserId, Now, RoleCodes.Admin);
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var detail = await mediator.Send(new AssignInstallationCommand(
                requestId, world.ProviderId, start, end));
            return new InstallationAttempt(true, detail, null, null);
        }
        catch (AppException exception)
        {
            return new InstallationAttempt(false, null, exception.Code, exception.Detail);
        }
        catch (Exception exception)
        {
            return new InstallationAttempt(false, null, "UNEXPECTED", exception.ToString());
        }
    }

    private async Task<InstallationAttempt> RescheduleAsync(
        World world,
        Guid requestId,
        PreferredWindowInput window)
    {
        try
        {
            await using var provider = BuildProvider(world.CustomerUserId, Now, RoleCodes.Customer);
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var detail = await mediator.Send(new RescheduleInstallationCommand(
                requestId, [window], "Customer requested another appointment"));
            return new InstallationAttempt(true, detail, null, null);
        }
        catch (AppException exception)
        {
            return new InstallationAttempt(false, null, exception.Code, exception.Detail);
        }
        catch (Exception exception)
        {
            return new InstallationAttempt(false, null, "UNEXPECTED", exception.ToString());
        }
    }

    private async Task<InstallationAttempt> StartAsync(World world, Guid requestId, Barrier? lockBarrier = null)
    {
        try
        {
            await using var provider = BuildProvider(world.ProviderUserId, Now, RoleCodes.ServiceProvider, lockBarrier);
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var detail = await mediator.Send(new StartInstallationCommand(requestId));
            return new InstallationAttempt(true, detail, null, null);
        }
        catch (AppException exception)
        {
            return new InstallationAttempt(false, null, exception.Code, exception.Detail);
        }
        catch (Exception exception)
        {
            return new InstallationAttempt(false, null, "UNEXPECTED", exception.ToString());
        }
    }

    private async Task<InstallationAttempt> CompleteAsync(World world, Guid requestId)
    {
        try
        {
            await using var provider = BuildProvider(world.ProviderUserId, Now, RoleCodes.ServiceProvider);
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var detail = await mediator.Send(new CompleteInstallationCommand(
                requestId, world.EvidenceFileId, "Installed and tested", "Technician One"));
            return new InstallationAttempt(true, detail, null, null);
        }
        catch (AppException exception)
        {
            return new InstallationAttempt(false, null, exception.Code, exception.Detail);
        }
        catch (Exception exception)
        {
            return new InstallationAttempt(false, null, "UNEXPECTED", exception.ToString());
        }
    }

    private async Task<InstallationAttempt> FailAsync(World world, Guid requestId, string reason)
    {
        try
        {
            await using var provider = BuildProvider(world.ProviderUserId, Now, RoleCodes.ServiceProvider);
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var detail = await mediator.Send(new FailInstallationCommand(requestId, reason));
            return new InstallationAttempt(true, detail, null, null);
        }
        catch (AppException exception)
        {
            return new InstallationAttempt(false, null, exception.Code, exception.Detail);
        }
        catch (Exception exception)
        {
            return new InstallationAttempt(false, null, "UNEXPECTED", exception.ToString());
        }
    }

    private async Task<InstallationAttempt> ConfirmAsync(
        World world,
        Guid requestId,
        bool satisfied,
        int? rating)
    {
        try
        {
            await using var provider = BuildProvider(world.CustomerUserId, Now, RoleCodes.Customer);
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var detail = await mediator.Send(new ConfirmInstallationCommand(
                requestId, satisfied, rating, "Great work", null, null));
            return new InstallationAttempt(true, detail, null, null);
        }
        catch (AppException exception)
        {
            return new InstallationAttempt(false, null, exception.Code, exception.Detail);
        }
        catch (Exception exception)
        {
            return new InstallationAttempt(false, null, "UNEXPECTED", exception.ToString());
        }
    }

    private InstallationRequest RawRequest(World world, string openKey, string requestNumber) =>
        InstallationRequest.Create(
            requestNumber,
            world.OrderId,
            null,
            world.CustomerUserId,
            "{\"governorate\":\"Cairo\",\"city\":\"Cairo\"}",
            "[]",
            openKey,
            "Raw item",
            "[]",
            "Customer",
            "+201234567890",
            null,
            null,
            null,
            Now);

    private static PreferredWindowInput Window(DateTimeOffset day, int fromHour = 9, int toHour = 11) =>
        new(DateOnly.FromDateTime(day.UtcDateTime), new TimeOnly(fromHour, 0), new TimeOnly(toHour, 0));

    private static string OpenKey(Guid itemId) => string.Join(",", new[] { itemId }.Distinct().OrderBy(id => id));

    private sealed record World(
        Guid CustomerUserId,
        Guid CustomerProfileId,
        Guid CompanyId,
        Guid ProviderId,
        Guid ProviderUserId,
        Guid AdminUserId,
        Guid OrderId,
        Guid ItemAId,
        Guid ItemBId,
        Guid EvidenceFileId);

    private sealed record CreateAttempt(bool Ok, InstallationCreateResult? Result, string? Code, string? Detail);

    private sealed record InstallationAttempt(bool Ok, InstallationDetailDto? Body, string? Code, string? Detail);

    private sealed class TestInstallationSettings : IInstallationSettings
    {
        public int WorkingHoursStartUtc => 8;
        public int WorkingHoursEndUtc => 20;
        public int SlotCapacityPerWindow => 1;
        public int DuplicateRescheduleWindowSeconds => 60;
    }

    /// <summary>Test decorator: signals a barrier just before the request row lock is taken.</summary>
    private sealed class BarrierInstallationStore(IInstallationStore inner, Barrier barrier) : IInstallationStore
    {
        public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken) => inner.BeginTransactionAsync(cancellationToken);
        public Task<DateTimeOffset> GetTransactionNowAsync(CancellationToken cancellationToken) => inner.GetTransactionNowAsync(cancellationToken);
        public Task SaveChangesAsync(CancellationToken cancellationToken) => inner.SaveChangesAsync(cancellationToken);
        public Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken) => inner.AddAuditAsync(audit, cancellationToken);
        public Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken) => inner.AddNotificationAsync(notification, cancellationToken);
        public Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken) => inner.NextSequenceAsync(sequence, cancellationToken);
        public Task<IReadOnlyList<Guid>> ListAdminUserIdsAsync(CancellationToken cancellationToken) => inner.ListAdminUserIdsAsync(cancellationToken);
        public Task<Order?> FindOrderAsync(Guid orderId, CancellationToken cancellationToken) => inner.FindOrderAsync(orderId, cancellationToken);
        public Task<IReadOnlyList<OrderItem>> ListOrderItemsAsync(IReadOnlyCollection<Guid> orderItemIds, CancellationToken cancellationToken) => inner.ListOrderItemsAsync(orderItemIds, cancellationToken);
        public Task<IReadOnlyList<VendorOrder>> ListVendorOrdersAsync(Guid orderId, CancellationToken cancellationToken) => inner.ListVendorOrdersAsync(orderId, cancellationToken);
        public Task<Guid?> FindCustomerProfileIdAsync(Guid customerUserId, CancellationToken cancellationToken) => inner.FindCustomerProfileIdAsync(customerUserId, cancellationToken);
        public Task<Address?> FindOwnedAddressAsync(Guid customerUserId, Guid addressId, CancellationToken cancellationToken) => inner.FindOwnedAddressAsync(customerUserId, addressId, cancellationToken);
        public Task<SouqSmart.Domain.Entities.ServiceProvider?> FindProviderAsync(Guid providerId, CancellationToken cancellationToken) => inner.FindProviderAsync(providerId, cancellationToken);
        public Task<SouqSmart.Domain.Entities.ServiceProvider?> FindProviderByUserIdAsync(Guid userId, CancellationToken cancellationToken) => inner.FindProviderByUserIdAsync(userId, cancellationToken);
        public Task<IReadOnlyList<SouqSmart.Domain.Entities.ServiceProvider>> ListCoveringProvidersAsync(string governorate, string city, CancellationToken cancellationToken) => inner.ListCoveringProvidersAsync(governorate, city, cancellationToken);
        public Task<bool> AreaHasInstallationServiceAsync(string governorate, string city, CancellationToken cancellationToken) => inner.AreaHasInstallationServiceAsync(governorate, city, cancellationToken);
        public Task<IReadOnlyList<SouqSmart.Domain.Entities.ServiceProvider>> ListProvidersByIdsAsync(IReadOnlyCollection<Guid> providerIds, CancellationToken cancellationToken) => inner.ListProvidersByIdsAsync(providerIds, cancellationToken);
        public Task AddRequestAsync(InstallationRequest request, CancellationToken cancellationToken) => inner.AddRequestAsync(request, cancellationToken);
        public Task<InstallationRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken) => inner.FindRequestAsync(id, cancellationToken);
        public Task<InstallationRequest?> FindOwnedRequestAsync(Guid customerUserId, Guid id, CancellationToken cancellationToken) => inner.FindOwnedRequestAsync(customerUserId, id, cancellationToken);
        public Task<InstallationRequest?> FindOpenByItemSetAsync(Guid customerUserId, string openItemSetKey, CancellationToken cancellationToken) => inner.FindOpenByItemSetAsync(customerUserId, openItemSetKey, cancellationToken);

        public Task<InstallationRequest?> LockRequestAsync(Guid id, CancellationToken cancellationToken)
        {
            barrier.SignalAndWait();
            return inner.LockRequestAsync(id, cancellationToken);
        }

        public Task AcquireItemSetLockAsync(Guid customerUserId, string openItemSetKey, CancellationToken cancellationToken) => inner.AcquireItemSetLockAsync(customerUserId, openItemSetKey, cancellationToken);
        public Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> ListCustomerRequestsAsync(Guid customerUserId, IReadOnlyCollection<string> statuses, DateTimeOffset? createdFrom, DateTimeOffset? createdTo, string sort, int pageIndex, int pageSize, CancellationToken cancellationToken) => inner.ListCustomerRequestsAsync(customerUserId, statuses, createdFrom, createdTo, sort, pageIndex, pageSize, cancellationToken);
        public Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> ListAdminRequestsAsync(IReadOnlyCollection<string> statuses, DateTimeOffset? createdFrom, DateTimeOffset? createdTo, string sort, int pageIndex, int pageSize, CancellationToken cancellationToken) => inner.ListAdminRequestsAsync(statuses, createdFrom, createdTo, sort, pageIndex, pageSize, cancellationToken);
        public Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> ListProviderRequestsAsync(Guid providerId, IReadOnlyCollection<string> statuses, DateTimeOffset? createdFrom, DateTimeOffset? createdTo, string sort, int pageIndex, int pageSize, CancellationToken cancellationToken) => inner.ListProviderRequestsAsync(providerId, statuses, createdFrom, createdTo, sort, pageIndex, pageSize, cancellationToken);
        public Task AddAppointmentAsync(InstallationAppointment appointment, CancellationToken cancellationToken) => inner.AddAppointmentAsync(appointment, cancellationToken);
        public Task AcquireProviderScheduleLockAsync(Guid providerId, CancellationToken cancellationToken) => inner.AcquireProviderScheduleLockAsync(providerId, cancellationToken);
        public Task<InstallationAppointment?> FindAppointmentAsync(Guid appointmentId, CancellationToken cancellationToken) => inner.FindAppointmentAsync(appointmentId, cancellationToken);
        public Task<IReadOnlyList<InstallationAppointment>> ListAppointmentsAsync(Guid requestId, CancellationToken cancellationToken) => inner.ListAppointmentsAsync(requestId, cancellationToken);
        public Task<InstallationAppointment?> FindLatestAppointmentAsync(Guid requestId, CancellationToken cancellationToken) => inner.FindLatestAppointmentAsync(requestId, cancellationToken);
        public Task<int> CountOverlappingAppointmentsAsync(Guid providerId, DateTimeOffset start, DateTimeOffset end, Guid? excludeAppointmentId, CancellationToken cancellationToken) => inner.CountOverlappingAppointmentsAsync(providerId, start, end, excludeAppointmentId, cancellationToken);
        public Task<IReadOnlyList<AuditLog>> ListAuditAsync(string entityType, Guid entityId, int take, CancellationToken cancellationToken) => inner.ListAuditAsync(entityType, entityId, take, cancellationToken);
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
