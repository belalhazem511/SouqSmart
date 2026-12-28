using System.Text.Json;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.API.HostedServices;
using SouqSmart.Application;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Orders;
using SouqSmart.Application.Features.Quotations;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;
using SouqSmart.Tests.S7;

namespace SouqSmart.Tests.S9.Database;

/// <summary>
/// S9 mandatory proofs on real PostgreSQL: real handlers through the real MediatR pipeline and EF
/// stores, real parallel tasks and real row locks/indexes. Each test asserts the invariant, never
/// which of several legitimate error codes a loser receives.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class QuotationConcurrencyTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    // -----------------------------------------------------------------------------------------
    // Proof 1: 20 concurrent accepts, same offer, same Idempotency-Key
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof1_twenty_concurrent_accepts_with_one_key_make_one_order_and_replay_it()
    {
        var world = await SeedWorldAsync(2);
        var request = await CreateRequestAsync(world);
        await SubmitAsync(world, request.RequestId);
        var offer = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 120m);

        var attempts = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => AcceptAsync(world, request.RequestId, offer.Id, 1, offer.Total.Amount, "shared-accept-key")));

        attempts.Should().OnlyContain(attempt => attempt.Ok, "a retry of a completed key replays 201");
        attempts.Select(attempt => attempt.Body!.OrderId).Distinct().Should().ContainSingle();
        attempts.Select(attempt => JsonSerializer.Serialize(attempt.Body)).Distinct().Should().HaveCount(1);

        await using var db = fixture.CreateContext();
        (await db.Orders.CountAsync(order => order.CustomerUserId == world.CustomerUserId)).Should().Be(1);
        (await db.QuotationOffers.AsNoTracking().SingleAsync(row => row.Id == offer.Id)).Status
            .Should().Be(QuotationOfferStatus.Accepted);
        (await db.QuotationRequests.AsNoTracking().SingleAsync(row => row.Id == request.RequestId)).Status
            .Should().Be(QuotationRequestStatus.Converted);
        (await db.IdempotencyRecords.CountAsync(record => record.Scope == "quotation.accept"
            && record.ResourceId == attempts[0].Body!.OrderId)).Should().Be(1);
    }

    [Fact]
    public async Task Proof1_the_same_key_with_a_different_payload_is_refused_and_writes_nothing()
    {
        var world = await SeedWorldAsync(2);
        var request = await CreateRequestAsync(world);
        await SubmitAsync(world, request.RequestId);
        var offer = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 120m);

        (await AcceptAsync(world, request.RequestId, offer.Id, 1, offer.Total.Amount, "reused-accept-key")).Ok.Should().BeTrue();
        var reused = await AcceptAsync(world, request.RequestId, offer.Id, 1, offer.Total.Amount + 1m, "reused-accept-key");

        reused.Ok.Should().BeFalse();
        reused.Code.Should().Be(ErrorCodes.IdempotencyKeyReused);

        await using var db = fixture.CreateContext();
        (await db.Orders.CountAsync(order => order.CustomerUserId == world.CustomerUserId)).Should().Be(1);
    }

    // -----------------------------------------------------------------------------------------
    // Proof 2: RACE-06, concurrent accepts of two different offers of one request
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof2_two_concurrent_accepts_of_two_offers_have_one_winner_one_order_and_the_other_offer_superseded()
    {
        var world = await SeedWorldAsync(2);
        var request = await CreateRequestAsync(world);
        await SubmitAsync(world, request.RequestId);
        var offerA = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 100m);
        var offerB = await CreateOfferAsync(world, 1, request.RequestId, request.ItemId, 90m);

        using var barrier = new Barrier(2);
        var tasks = new[]
        {
            Task.Run(async () => { barrier.SignalAndWait(); return await AcceptAsync(world, request.RequestId, offerA.Id, 1, offerA.Total.Amount, "race-a"); }),
            Task.Run(async () => { barrier.SignalAndWait(); return await AcceptAsync(world, request.RequestId, offerB.Id, 1, offerB.Total.Amount, "race-b"); }),
        };
        var attempts = await Task.WhenAll(tasks);

        attempts.Count(attempt => attempt.Ok).Should().Be(1, "exactly one accept wins the request");
        attempts.Count(attempt => !attempt.Ok).Should().Be(1);
        attempts.Single(attempt => !attempt.Ok).Code.Should().BeOneOf(
            ErrorCodes.OfferAlreadyAccepted, ErrorCodes.OfferNotLatest, ErrorCodes.OfferAlreadyDecided);

        await using var db = fixture.CreateContext();
        var offers = await db.QuotationOffers.AsNoTracking()
            .Where(row => row.QuotationRequestId == request.RequestId).ToListAsync();
        offers.Count(row => row.Status == QuotationOfferStatus.Accepted).Should().Be(1);
        offers.Count(row => row.Status == QuotationOfferStatus.Superseded).Should().Be(1, "the losing offer is rejected, never left open");

        var winnerId = offers.Single(row => row.Status == QuotationOfferStatus.Accepted).Id;
        var row = await db.QuotationRequests.AsNoTracking().SingleAsync(candidate => candidate.Id == request.RequestId);
        row.Status.Should().Be(QuotationRequestStatus.Converted);
        row.AcceptedOfferId.Should().Be(winnerId);
        row.ConvertedOrderId.Should().NotBeNull();
        (await db.Orders.CountAsync(order => order.CustomerUserId == world.CustomerUserId)).Should().Be(1);
    }

    [Fact]
    public async Task Proof2_the_partial_unique_index_is_the_final_guard_for_one_accepted_offer()
    {
        var world = await SeedWorldAsync(2);
        var request = await CreateRequestAsync(world);
        await SubmitAsync(world, request.RequestId);
        var offerA = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 100m);
        var offerB = await CreateOfferAsync(world, 1, request.RequestId, request.ItemId, 90m);

        // Deliberately bypass the handler's request-row lock: two transactions call the conditional
        // accept on two different offers directly. The partial unique index decides.
        async Task<bool> RawAcceptAsync(Guid offerId, Guid companyId)
        {
            await using var db = fixture.CreateContext();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var store = new QuotationStore(db);
            try
            {
                var updated = await store.TryAcceptOfferAsync(offerId, companyId, 1, Now, CancellationToken.None);
                await transaction.CommitAsync();
                return updated;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                await transaction.RollbackAsync();
                return false;
            }
        }

        using var barrier = new Barrier(2);
        var attempts = await Task.WhenAll(
            Task.Run(async () => { barrier.SignalAndWait(); return await RawAcceptAsync(offerA.Id, offerA.Company.Id); }),
            Task.Run(async () => { barrier.SignalAndWait(); return await RawAcceptAsync(offerB.Id, offerB.Company.Id); }));

        attempts.Count(ok => ok).Should().Be(1, "the partial unique index allows only one Accepted row per request");

        await using var db = fixture.CreateContext();
        (await db.QuotationOffers.AsNoTracking()
            .CountAsync(row => row.QuotationRequestId == request.RequestId && row.Status == QuotationOfferStatus.Accepted))
            .Should().Be(1);
    }

    // -----------------------------------------------------------------------------------------
    // Proof 3: accept vs vendor revision
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof3_accept_versus_vendor_revision_never_creates_an_order_at_an_unaccepted_version()
    {
        var world = await SeedWorldAsync(2);
        var request = await CreateRequestAsync(world);
        await SubmitAsync(world, request.RequestId);
        var offer = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 120m);
        var etag = await OfferEtagAsync(offer.Id);

        using var barrier = new Barrier(2);
        var acceptTask = Task.Run(async () =>
        {
            barrier.SignalAndWait();
            return await AcceptAsync(world, request.RequestId, offer.Id, 1, offer.Total.Amount, "accept-vs-revise");
        });
        var reviseTask = Task.Run(async () =>
        {
            barrier.SignalAndWait();
            return await ReviseAsync(world, 0, offer.Id, request.RequestId, request.ItemId, 140m, etag);
        });
        await Task.WhenAll(acceptTask, reviseTask);
        var accept = await acceptTask;

        await using var db = fixture.CreateContext();
        var orders = await db.Orders.AsNoTracking().Where(order => order.CustomerUserId == world.CustomerUserId).ToListAsync();
        var offers = await db.QuotationOffers.AsNoTracking()
            .Where(row => row.QuotationRequestId == request.RequestId).ToListAsync();

        if (accept.Ok)
        {
            // Accept won: the accepted version is the one the customer sent, and no newer version exists.
            offers.Count(row => row.Status == QuotationOfferStatus.Accepted).Should().Be(1);
            offers.Single(row => row.Status == QuotationOfferStatus.Accepted).Version.Should().Be(1);
            offers.Should().NotContain(row => row.Version == 2 && row.Status != QuotationOfferStatus.Draft,
                "a revision must not be submitted after the offer was accepted");
            orders.Should().ContainSingle();
            var order = orders.Single();
            var items = await db.OrderItems.AsNoTracking().Where(item => item.OrderId == order.Id).ToListAsync();
            items.Should().OnlyContain(item => item.UnitPrice == 120m, "the order snapshot is the accepted version's price");
        }
        else
        {
            orders.Should().BeEmpty("no order may exist when the accept lost");
        }

        // In every interleaving there is at most one accepted offer and at most one order.
        offers.Count(row => row.Status == QuotationOfferStatus.Accepted).Should().BeLessThanOrEqualTo(1);
        (await db.QuotationRequests.AsNoTracking().SingleAsync(row => row.Id == request.RequestId)).ConvertedOrderId
            .Should().Be(orders.Count == 0 ? null : orders[0].Id);
    }

    [Fact]
    public async Task Proof3_a_stale_version_is_refused_and_the_accepted_latest_version_is_the_snapshot()
    {
        var world = await SeedWorldAsync(2);
        var request = await CreateRequestAsync(world);
        await SubmitAsync(world, request.RequestId);
        var v1 = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 120m);
        var revised = await ReviseAsync(world, 0, v1.Id, request.RequestId, request.ItemId, 150m, await OfferEtagAsync(v1.Id));
        revised.Ok.Should().BeTrue();
        revised.Body!.Version.Should().Be(2);

        // Stale version numbers: old offer id (superseded) and the new id with the version the customer saw.
        (await AcceptAsync(world, request.RequestId, v1.Id, 1, v1.Total.Amount, "stale-1")).Code
            .Should().Be(ErrorCodes.OfferNotLatest);
        (await AcceptAsync(world, request.RequestId, revised.Body.Id, 1, revised.Body.Total.Amount, "stale-2")).Code
            .Should().Be(ErrorCodes.OfferNotLatest);

        await using (var db = fixture.CreateContext())
        {
            (await db.Orders.CountAsync(order => order.CustomerUserId == world.CustomerUserId)).Should().Be(0);
        }

        var accepted = await AcceptAsync(world, request.RequestId, revised.Body.Id, 2, revised.Body.Total.Amount, "fresh");
        accepted.Ok.Should().BeTrue();

        await using var check = fixture.CreateContext();
        var order = await check.Orders.AsNoTracking().SingleAsync(row => row.Id == accepted.Body!.OrderId);
        order.Status.Should().Be(OrderStatus.PendingPayment);
        order.GrandTotal.Should().Be(150m);
        order.Subtotal.Should().Be(150m);
        var items = await check.OrderItems.AsNoTracking().Where(item => item.OrderId == order.Id).ToListAsync();
        items.Should().ContainSingle().Which.UnitPrice.Should().Be(150m);
        var vendorOrder = await check.VendorOrders.AsNoTracking().SingleAsync(row => row.OrderId == order.Id);
        vendorOrder.Subtotal.Should().Be(150m);
        (await check.Payments.CountAsync(payment => payment.PaymentGroupId == accepted.Body!.PaymentGroupId)).Should().Be(0,
            "quotation acceptance leaves the payment method open");
        (await check.PaymentGroups.AsNoTracking().CountAsync(group => group.Id == accepted.Body!.PaymentGroupId)).Should().Be(1);
    }

    // -----------------------------------------------------------------------------------------
    // Proof 4: RACE-07, accept vs expiry
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof4_a_slow_application_clock_cannot_accept_a_request_that_is_expired_by_database_time()
    {
        var world = await SeedWorldAsync(2);
        var request = await CreateRequestAsync(world);
        await SubmitAsync(world, request.RequestId);
        var offer = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 120m);

        // The database clock says the request expired one second ago.
        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE quotation_requests SET expires_at = now() - interval '1 second' WHERE id = {0}", request.RequestId);
        }

        // An API instance whose application clock is a month behind must refuse the accept
        // because the database clock says the request expired.
        var accept = await AcceptAsync(world, request.RequestId, offer.Id, 1, offer.Total.Amount, "skew-slow", Now.AddMonths(-1));
        accept.Ok.Should().BeFalse("a slow application clock must not accept past the database expiry");
        accept.Code.Should().Be(ErrorCodes.QuotationExpired);

        await using (var checkDb = fixture.CreateContext())
        {
            var row = await checkDb.QuotationRequests.AsNoTracking().SingleAsync(candidate => candidate.Id == request.RequestId);
            row.Status.Should().Be(QuotationRequestStatus.OffersReceived, "the refused accept writes nothing");
            row.ConvertedOrderId.Should().BeNull();
            (await checkDb.Orders.CountAsync(order => order.CustomerUserId == world.CustomerUserId)).Should().Be(0);
            (await checkDb.QuotationOffers.AsNoTracking()
                .CountAsync(candidate => candidate.QuotationRequestId == request.RequestId
                                         && candidate.Status == QuotationOfferStatus.Accepted)).Should().Be(0);
        }

        // The expiry pass on an instance whose application clock is two months behind agrees with
        // the same database clock and expires the request once.
        await using var provider = BuildWorkerProvider(Now.AddMonths(-2));
        var service = provider.GetRequiredService<QuotationExpiryService>();
        await service.RunOnceAsync(CancellationToken.None);

        await using var finalDb = fixture.CreateContext();
        (await finalDb.QuotationRequests.AsNoTracking().SingleAsync(candidate => candidate.Id == request.RequestId)).Status
            .Should().Be(QuotationRequestStatus.Expired);
        await service.RunOnceAsync(CancellationToken.None);
        (await finalDb.QuotationRequests.AsNoTracking().SingleAsync(candidate => candidate.Id == request.RequestId)).Status
            .Should().Be(QuotationRequestStatus.Expired);
        (await finalDb.Orders.CountAsync(order => order.CustomerUserId == world.CustomerUserId)).Should().Be(0);
    }

    [Fact]
    public async Task Proof4_a_fast_application_clock_cannot_expire_a_request_or_offer_that_is_still_valid_by_database_time()
    {
        var world = await SeedWorldAsync(2);
        var request = await CreateRequestAsync(world);
        await SubmitAsync(world, request.RequestId, expiresInDays: 10);
        var offer = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 120m);

        // An API instance whose application clock is 30 days ahead runs the sweep: this request
        // and its offer are still valid by database time, so they must not be expired.
        await using var provider = BuildWorkerProvider(Now.AddDays(30));
        var service = provider.GetRequiredService<QuotationExpiryService>();
        _ = await service.RunOnceAsync(CancellationToken.None);

        await using (var before = fixture.CreateContext())
        {
            (await before.QuotationRequests.AsNoTracking().SingleAsync(row => row.Id == request.RequestId)).Status
                .Should().Be(QuotationRequestStatus.OffersReceived, "a fast application clock must not expire early");
            (await before.QuotationOffers.AsNoTracking().SingleAsync(row => row.Id == offer.Id)).Status
                .Should().Be(QuotationOfferStatus.Submitted);
        }

        // An accept from the same fast-clock instance still works because the database clock decides.
        var accepted = await AcceptAsync(world, request.RequestId, offer.Id, 1, offer.Total.Amount, "skew-fast", Now.AddDays(30));
        accepted.Ok.Should().BeTrue();

        await using var db = fixture.CreateContext();
        (await db.QuotationRequests.AsNoTracking().SingleAsync(row => row.Id == request.RequestId)).Status
            .Should().Be(QuotationRequestStatus.Converted);
        (await db.Orders.CountAsync(order => order.CustomerUserId == world.CustomerUserId)).Should().Be(1);
    }

    [Fact]
    public async Task Proof_a_the_order_keeps_the_accepted_quoted_prices_when_catalog_and_offer_rows_change_later()
    {
        var world = await SeedWorldAsync(2);
        var stock = await SeedVariantOfferAsync(world.Companies[0].CompanyId, stock: 5, price: 25m);
        var request = await CreateRequestAsync(world, variantId: stock.VariantId);
        await SubmitAsync(world, request.RequestId);
        var offer = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 90m, variantId: stock.VariantId);

        var accepted = await AcceptAsync(world, request.RequestId, offer.Id, 1, offer.Total.Amount, "price-integrity");
        accepted.Ok.Should().BeTrue();

        // After the accept, change the catalog price and the quotation offer rows directly.
        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync("UPDATE seller_offers SET price = 999 WHERE id = {0}", stock.OfferId);
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE quotation_offers SET total_amount = 999, subtotal = 999 WHERE id = {0}", offer.Id);
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE quotation_offer_items SET unit_price = 999, line_total = 999 WHERE quotation_offer_id = {0}", offer.Id);
        }

        await using var check = fixture.CreateContext();
        var order = await check.Orders.AsNoTracking().SingleAsync(row => row.Id == accepted.Body!.OrderId);
        order.GrandTotal.Should().Be(90m, "the order snapshot never reprices");
        order.Subtotal.Should().Be(90m);
        var item = await check.OrderItems.AsNoTracking().SingleAsync(row => row.OrderId == order.Id);
        item.UnitPrice.Should().Be(90m);
        item.LineTotal.Should().Be(90m);
        var vendorOrder = await check.VendorOrders.AsNoTracking().SingleAsync(row => row.OrderId == order.Id);
        vendorOrder.Subtotal.Should().Be(90m);
    }

    [Fact]
    public async Task Proof_e_admin_assignment_is_idempotent_records_the_actor_and_refuses_closed_expired_and_accepted_requests()
    {
        var world = await SeedWorldAsync(2);
        var adminId = Guid.NewGuid();
        var companyA = world.Companies[0].CompanyId;
        var companyB = world.Companies[1].CompanyId;

        var open = await CreateRequestAsync(world);
        await SubmitAsync(world, open.RequestId, companyIds: [companyA]);

        var first = await AssignAsync(world, adminId, open.RequestId, [companyB]);
        first.Ok.Should().BeTrue();
        first.Body!.RecipientCount.Should().Be(2);
        var second = await AssignAsync(world, adminId, open.RequestId, [companyA, companyB]);
        second.Ok.Should().BeTrue("a duplicate assignment answers with the same detail");
        second.Body!.RecipientCount.Should().Be(2);

        await using (var db = fixture.CreateContext())
        {
            (await db.QuotationRecipients.AsNoTracking().CountAsync(row => row.QuotationRequestId == open.RequestId)).Should().Be(2);
            var audits = await db.AuditLogs.AsNoTracking()
                .Where(row => row.Action == "QuotationAssigned" && row.EntityId == open.RequestId.ToString()).ToListAsync();
            audits.Should().NotBeEmpty();
            audits.Should().OnlyContain(row => row.ActorUserId == adminId && row.CreatedAt > DateTimeOffset.MinValue);
        }

        // Expired by database time while the status is still Open: refused.
        var expired = await CreateRequestAsync(world);
        await SubmitAsync(world, expired.RequestId, companyIds: [companyA]);
        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE quotation_requests SET expires_at = now() - interval '1 second' WHERE id = {0}", expired.RequestId);
        }

        (await AssignAsync(world, adminId, expired.RequestId, [companyB])).Code.Should().Be(ErrorCodes.QuotationExpired);

        // Cancelled: refused.
        var cancelled = await CreateRequestAsync(world);
        await SubmitAsync(world, cancelled.RequestId, companyIds: [companyA]);
        await using (var scope = BuildProvider(world.CustomerUserId, Now).CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(
                new CancelQuotationCommand(cancelled.RequestId, "changed"));
        }

        (await AssignAsync(world, adminId, cancelled.RequestId, [companyB])).Code.Should().Be(ErrorCodes.IllegalStateTransition);

        // Accepted (Converted): refused.
        var accepted = await CreateRequestAsync(world);
        await SubmitAsync(world, accepted.RequestId, companyIds: [companyA]);
        var offer = await CreateOfferAsync(world, 0, accepted.RequestId, accepted.ItemId, 120m);
        (await AcceptAsync(world, accepted.RequestId, offer.Id, 1, offer.Total.Amount, "accept-before-assign")).Ok.Should().BeTrue();
        (await AssignAsync(world, adminId, accepted.RequestId, [companyB])).Code.Should().Be(ErrorCodes.IllegalStateTransition);
    }

    [Fact]
    public async Task Proof4_the_expiry_worker_through_real_di_is_idempotent_and_one_bad_row_does_not_stop_the_batch()
    {
        var world = await SeedWorldAsync(2);
        var good = new List<(Guid RequestId, Guid OfferId)>();
        for (var index = 0; index < 2; index++)
        {
            var request = await CreateRequestAsync(world);
            await SubmitAsync(world, request.RequestId, expiresInDays: 1);
            var offer = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 120m, validUntil: Now.AddDays(5));
            good.Add((request.RequestId, offer.Id));
        }

        var badRequest = await CreateRequestAsync(world);
        await SubmitAsync(world, badRequest.RequestId, expiresInDays: 1);
        var badOffer = await CreateOfferAsync(world, 0, badRequest.RequestId, badRequest.ItemId, 120m, validUntil: Now.AddDays(5));

        // Make all three requests due by the database clock (the worker's clock is database time).
        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE quotation_requests SET expires_at = now() - interval '1 minute' WHERE id = ANY({0})",
                new[] { good[0].RequestId, good[1].RequestId, badRequest.RequestId });
        }

        // A trigger makes exactly one due row fail its transition: the batch must log and continue.
        await using (var db = fixture.CreateContext())
        {
            var triggerSql = "CREATE OR REPLACE FUNCTION s9_fail_one_request() RETURNS trigger AS $$\n"
                + "BEGIN\n"
                + "    IF OLD.id = '" + badRequest.RequestId.ToString() + "' THEN\n"
                + "        RAISE EXCEPTION 'injected expiry failure for test';\n"
                + "    END IF;\n"
                + "    RETURN NEW;\n"
                + "END;\n"
                + "$$ LANGUAGE plpgsql;\n"
                + "CREATE TRIGGER s9_fail_one_request_trigger BEFORE UPDATE ON quotation_requests\n"
                + "FOR EACH ROW EXECUTE FUNCTION s9_fail_one_request();";
            await db.Database.ExecuteSqlRawAsync(triggerSql);
        }

        try
        {
            await using var provider = BuildWorkerProvider(Now.AddDays(2));
            var service = provider.GetRequiredService<QuotationExpiryService>();

            var first = await service.RunOnceAsync(CancellationToken.None);
            first.RequestsExpired.Should().Be(2, "both good requests expire past the bad row");
            first.Failures.Should().BeGreaterThanOrEqualTo(1);

            var second = await service.RunOnceAsync(CancellationToken.None);
            second.RequestsExpired.Should().Be(0, "a second sweep is a no-op for committed rows");
        }
        finally
        {
            await using var db = fixture.CreateContext();
            await db.Database.ExecuteSqlRawAsync(
                "DROP TRIGGER IF EXISTS s9_fail_one_request_trigger ON quotation_requests; DROP FUNCTION IF EXISTS s9_fail_one_request();");
        }

        await using var check = fixture.CreateContext();
        foreach (var (requestId, offerId) in good)
        {
            (await check.QuotationRequests.AsNoTracking().SingleAsync(row => row.Id == requestId)).Status
                .Should().Be(QuotationRequestStatus.Expired);
            (await check.QuotationOffers.AsNoTracking().SingleAsync(row => row.Id == offerId)).Status
                .Should().Be(QuotationOfferStatus.Expired);
        }

        (await check.QuotationRequests.AsNoTracking().SingleAsync(row => row.Id == badRequest.RequestId)).Status
            .Should().Be(QuotationRequestStatus.OffersReceived, "the bad row stays untouched for the next run");
        (await check.QuotationOffers.AsNoTracking().SingleAsync(row => row.Id == badOffer.Id)).Status
            .Should().Be(QuotationOfferStatus.Submitted);
    }

    // -----------------------------------------------------------------------------------------
    // Proof 5: accept when stock fails, and the stock path when it succeeds
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof5_accept_when_stock_fails_creates_nothing_leaks_no_reservation_and_leaves_the_request_open()
    {
        var world = await SeedWorldAsync(2);
        var stock = await SeedVariantOfferAsync(world.Companies[0].CompanyId, stock: 1, price: 25m);
        var request = await CreateRequestAsync(world, variantId: stock.VariantId);
        await SubmitAsync(world, request.RequestId);
        var offer = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 90m, variantId: stock.VariantId);

        // Drain the unit through a committed checkout-style hold so the conditional reserve fails.
        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE inventories SET quantity_reserved = quantity_on_hand WHERE id = {0}", stock.InventoryId);
        }

        var failed = await AcceptAsync(world, request.RequestId, offer.Id, 1, offer.Total.Amount, "stock-fail");

        failed.Ok.Should().BeFalse();
        failed.Code.Should().Be(ErrorCodes.OutOfStock);

        await using var check = fixture.CreateContext();
        (await check.Orders.CountAsync(order => order.CustomerUserId == world.CustomerUserId)).Should().Be(0);
        (await check.InventoryReservations.CountAsync(reservation => reservation.SellerOfferId == stock.OfferId)).Should().Be(0,
            "no reservation leaks on failure");
        (await check.QuotationOffers.AsNoTracking().SingleAsync(row => row.Id == offer.Id)).Status
            .Should().Be(QuotationOfferStatus.Submitted, "the offer is not silently accepted");
        (await check.QuotationRequests.AsNoTracking().SingleAsync(row => row.Id == request.RequestId)).Status
            .Should().Be(QuotationRequestStatus.OffersReceived, "the request stays open");

        // Restore stock and accept: the quoted price (90), not the catalog price (25), is snapshotted.
        await using (var db = fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE inventories SET quantity_reserved = 0 WHERE id = {0}", stock.InventoryId);
        }

        var accepted = await AcceptAsync(world, request.RequestId, offer.Id, 1, offer.Total.Amount, "stock-ok");
        accepted.Ok.Should().BeTrue();

        await using var final = fixture.CreateContext();
        var order = await final.Orders.AsNoTracking().SingleAsync(row => row.Id == accepted.Body!.OrderId);
        order.GrandTotal.Should().Be(90m);
        var item = await final.OrderItems.AsNoTracking().SingleAsync(row => row.OrderId == order.Id);
        item.UnitPrice.Should().Be(90m, "the order snapshot comes from the accepted offer, not the catalog");
        item.ProductVariantId.Should().Be(stock.VariantId);
        var inventory = await final.Inventories.AsNoTracking().SingleAsync(row => row.Id == stock.InventoryId);
        inventory.QuantityOnHand.Should().Be(0);
        inventory.QuantityReserved.Should().Be(0);
        (await final.InventoryReservations.AsNoTracking().CountAsync(row => row.SellerOfferId == stock.OfferId)).Should().Be(1);
    }

    // -----------------------------------------------------------------------------------------
    // Proof 6: two concurrent revisions + duplicate assignment
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof6_two_concurrent_revisions_of_one_offer_have_one_winner_and_one_new_version()
    {
        var world = await SeedWorldAsync(2);
        var request = await CreateRequestAsync(world);
        await SubmitAsync(world, request.RequestId);
        var v1 = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 120m);
        var etag = await OfferEtagAsync(v1.Id);

        using var barrier = new Barrier(2);
        var tasks = new[]
        {
            Task.Run(async () => { barrier.SignalAndWait(); return await ReviseAsync(world, 0, v1.Id, request.RequestId, request.ItemId, 130m, etag); }),
            Task.Run(async () => { barrier.SignalAndWait(); return await ReviseAsync(world, 0, v1.Id, request.RequestId, request.ItemId, 140m, etag); }),
        };
        var results = await Task.WhenAll(tasks);

        results.Count(result => result.Ok).Should().Be(1, "one revision wins the version token");

        await using var db = fixture.CreateContext();
        var offers = await db.QuotationOffers.AsNoTracking()
            .Where(row => row.QuotationRequestId == request.RequestId && row.CompanyId == world.Companies[0].CompanyId)
            .OrderBy(row => row.Version).ToListAsync();
        offers.Should().HaveCount(2);
        offers[0].Status.Should().Be(QuotationOfferStatus.Superseded);
        offers[1].Version.Should().Be(2);
        offers[1].Status.Should().Be(QuotationOfferStatus.Submitted);
        offers[1].TotalAmount.Should().Be(results.Single(result => result.Ok).Body!.Total.Amount);
    }

    [Fact]
    public async Task Proof6_the_supersede_condition_has_exactly_one_winner_without_the_request_lock()
    {
        var world = await SeedWorldAsync(2);
        var request = await CreateRequestAsync(world);
        await SubmitAsync(world, request.RequestId);
        var v1 = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 120m);

        async Task<bool> RawSupersedeAsync()
        {
            await using var db = fixture.CreateContext();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var store = new QuotationStore(db);
            var updated = await store.TrySupersedeForRevisionAsync(v1.Id, 1, Now, CancellationToken.None);
            await transaction.CommitAsync();
            return updated;
        }

        using var barrier = new Barrier(2);
        var results = await Task.WhenAll(
            Task.Run(async () => { barrier.SignalAndWait(); return await RawSupersedeAsync(); }),
            Task.Run(async () => { barrier.SignalAndWait(); return await RawSupersedeAsync(); }));

        results.Count(ok => ok).Should().Be(1, "the conditional update on the current status decides the revision race");
    }

    [Fact]
    public async Task Proof6_duplicate_vendor_assignment_is_unique_per_request_and_company()
    {
        var world = await SeedWorldAsync(2);
        var request = await CreateRequestAsync(world);
        await SubmitAsync(world, request.RequestId, companyIds: [world.Companies[0].CompanyId]);
        var companyId = world.Companies[1].CompanyId;

        async Task<bool> RawAssignAsync()
        {
            await using var db = fixture.CreateContext();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var store = new QuotationStore(db);
            await store.AddRecipientsAsync([QuotationRecipient.Invite(request.RequestId, companyId, Now)], CancellationToken.None);
            try
            {
                await store.SaveChangesAsync(CancellationToken.None);
                await transaction.CommitAsync();
                return true;
            }
            catch (AppException)
            {
                await transaction.RollbackAsync();
                return false;
            }
        }

        using var barrier = new Barrier(2);
        var results = await Task.WhenAll(
            Task.Run(async () => { barrier.SignalAndWait(); return await RawAssignAsync(); }),
            Task.Run(async () => { barrier.SignalAndWait(); return await RawAssignAsync(); }));

        results.Count(ok => ok).Should().Be(1, "the unique (quotation, company) index allows one recipient row");

        await using var db = fixture.CreateContext();
        (await db.QuotationRecipients.AsNoTracking()
            .CountAsync(row => row.QuotationRequestId == request.RequestId && row.CompanyId == companyId)).Should().Be(1);
    }

    // -----------------------------------------------------------------------------------------
    // Proof 7: opposite item order reservations never deadlock
    // -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Proof7_two_accepts_with_opposite_item_order_never_deadlock()
    {
        var world = await SeedWorldAsync(1);
        var companyId = world.Companies[0].CompanyId;
        var first = await SeedVariantOfferAsync(companyId, stock: 10, price: 25m);
        var second = await SeedVariantOfferAsync(companyId, stock: 10, price: 30m);

        var requestA = await CreateRequestAsync(world, variantIds: [first.VariantId, second.VariantId]);
        await SubmitAsync(world, requestA.RequestId);
        var offerA = await CreateOfferAsync(
            world, 0, requestA.RequestId, requestA.ItemId, 25m, variantId: first.VariantId,
            extraLines: [(requestA.ExtraItemIds![0], 30m, second.VariantId)]);

        var requestB = await CreateRequestAsync(world, variantIds: [second.VariantId, first.VariantId]);
        await SubmitAsync(world, requestB.RequestId);
        var offerB = await CreateOfferAsync(
            world, 0, requestB.RequestId, requestB.ItemId, 30m, variantId: second.VariantId,
            extraLines: [(requestB.ExtraItemIds![0], 25m, first.VariantId)]);

        using var barrier = new Barrier(2);
        var attempts = await Task.WhenAll(
            Task.Run(async () => { barrier.SignalAndWait(); return await AcceptAsync(world, requestA.RequestId, offerA.Id, 1, offerA.Total.Amount, "order-a"); }),
            Task.Run(async () => { barrier.SignalAndWait(); return await AcceptAsync(world, requestB.RequestId, offerB.Id, 1, offerB.Total.Amount, "order-b"); }));

        attempts.Should().OnlyContain(attempt => attempt.Ok, "the shared placement service reserves in one global offer-id order");

        await using var db = fixture.CreateContext();
        var inventoryA = await db.Inventories.AsNoTracking().SingleAsync(row => row.Id == first.InventoryId);
        var inventoryB = await db.Inventories.AsNoTracking().SingleAsync(row => row.Id == second.InventoryId);
        inventoryA.QuantityOnHand.Should().Be(8);
        inventoryB.QuantityOnHand.Should().Be(8);
        inventoryA.QuantityReserved.Should().Be(0);
        inventoryB.QuantityReserved.Should().Be(0);
    }

    [Fact]
    public async Task Proof_an_offer_line_without_a_variant_inherits_the_request_item_variant_and_reserves_stock()
    {
        var world = await SeedWorldAsync(2);
        var stock = await SeedVariantOfferAsync(world.Companies[0].CompanyId, stock: 5, price: 25m);
        var request = await CreateRequestAsync(world, variantId: stock.VariantId);
        await SubmitAsync(world, request.RequestId);

        // The vendor prices the item without naming the variant: it inherits the variant the
        // customer asked for, so an accept reserves that stock (not a description-only line).
        var offer = await CreateOfferAsync(world, 0, request.RequestId, request.ItemId, 90m);
        await using (var db = fixture.CreateContext())
        {
            var line = await db.QuotationOfferItems.AsNoTracking().SingleAsync(row => row.QuotationOfferId == offer.Id);
            line.ProductVariantId.Should().Be(stock.VariantId);
        }

        var accepted = await AcceptAsync(world, request.RequestId, offer.Id, 1, offer.Total.Amount, "inherit-variant");
        accepted.Ok.Should().BeTrue();

        await using var check = fixture.CreateContext();
        var item = await check.OrderItems.AsNoTracking().SingleAsync(row => row.OrderId == accepted.Body!.OrderId);
        item.ProductVariantId.Should().Be(stock.VariantId);
        item.UnitPrice.Should().Be(90m);
        (await check.InventoryReservations.AsNoTracking()
            .CountAsync(row => row.SellerOfferId == stock.OfferId && row.Quantity == 1)).Should().Be(1);
    }

    // -----------------------------------------------------------------------------------------
    // Harness
    // -----------------------------------------------------------------------------------------

    private ServiceProvider BuildProvider(Guid userId, DateTimeOffset now, Guid? companyId = null, string? roleCode = null)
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
        services.AddScoped<ICallerContextAccessor>(_ => new S9Caller(userId, companyId, roleCode));
        var fixedClock = new FixedClock(now);
        services.AddSingleton<TimeProvider>(fixedClock);
        services.AddSingleton<IClock>(new SouqSmart.Tests.S1.TimeProviderClock(fixedClock));
        services.AddSingleton<ICheckoutFaultInjector>(new NullCheckoutFaultInjector());
        services.AddSingleton<IQuotationSettings>(new TestQuotationSettings());

        return services.BuildServiceProvider();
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
        services.AddScoped<IQuotationStore, QuotationStore>();
        services.AddScoped<IAccountStore, AccountStore>();
        services.AddScoped<ICallerContextAccessor>(_ => new S9Caller(Guid.NewGuid(), null, null));
        var fixedClock = new FixedClock(now);
        services.AddSingleton<TimeProvider>(fixedClock);
        services.AddSingleton<IClock>(new SouqSmart.Tests.S1.TimeProviderClock(fixedClock));
        services.Configure<QuotationExpiryOptions>(options =>
        {
            options.Enabled = true;
            options.BatchSize = 50;
        });
        services.AddSingleton<QuotationExpiryService>();

        return services.BuildServiceProvider();
    }

    private async Task<World> SeedWorldAsync(int companyCount)
    {
        await using var db = fixture.CreateContext();

        var propertyType = PropertyType.Create($"apt-{Guid.NewGuid():N}"[..20], "شقة", "Apartment", 1, Now);
        db.PropertyTypes.Add(propertyType);
        var roomType = RoomType.Create($"kitchen-{Guid.NewGuid():N}"[..24], "مطبخ", "Kitchen", 1, Now);
        db.RoomTypes.Add(roomType);
        var category = Category.Create(null, $"cat-{Guid.NewGuid():N}"[..18], "تصنيف", "Category", null, null, null, 0, Now);
        db.Categories.Add(category);

        var customer = UserAccount.Register(
            $"s9-customer-{Guid.NewGuid():N}@example.com", "hash", "Customer", "One",
            AccountType.Individual, "en", Now);
        db.UserAccounts.Add(customer);
        var profile = CustomerProfile.Create(customer.Id, "Customer", "One", Now);
        db.CustomerProfiles.Add(profile);

        var companies = new List<CompanySeed>();
        for (var index = 0; index < companyCount; index++)
        {
            var companyType = CompanyType.Create(Guid.NewGuid(), $"s9-type-{Guid.NewGuid():N}"[..22], "بائع", "Seller");
            db.CompanyTypes.Add(companyType);
            var company = Company.CreateDraft(
                $"s9-seller-{Guid.NewGuid():N}"[..22], "بائع", $"Seller {index}", "بائع", $"Seller {index}",
                companyType.Id, $"s9-{Guid.NewGuid():N}@example.com",
                $"+201{Random.Shared.Next(100000000, 999999999)}", null, null, Now);
            db.Companies.Add(company);
            var vendorUser = UserAccount.Register(
                $"s9-vendor-{Guid.NewGuid():N}@example.com", "hash", "Vendor", $"V{index}",
                AccountType.Individual, "en", Now);
            db.UserAccounts.Add(vendorUser);
            companies.Add(new CompanySeed(company.Id, vendorUser.Id));
        }

        await db.SaveChangesAsync();
        foreach (var company in companies)
        {
            await db.Database.ExecuteSqlRawAsync("UPDATE companies SET status = 'Approved' WHERE id = {0}", company.CompanyId);
        }

        return new World(propertyType.Id, roomType.Id, category.Id, customer.Id, profile.Id, companies);
    }

    private async Task<(Guid ProductId, Guid VariantId, Guid OfferId, Guid InventoryId)> SeedVariantOfferAsync(
        Guid companyId, int stock, decimal price)
    {
        await using var db = fixture.CreateContext();
        var category = await db.Categories.AsNoTracking().FirstAsync();
        var product = Product.Create(
            $"s9-phone-{Guid.NewGuid():N}"[..22], "هاتف", "Phone", "short", "short", "full", "full",
            null, category.Id, companyId, Now);
        product.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now);
        db.Products.Add(product);
        var variant = ProductVariant.Create(
            product.Id, $"S9-{Guid.NewGuid():N}"[..16], "نسخة", "Variant", null,
            new Dictionary<string, string>(), null, null, null, null, true, Now);
        db.ProductVariants.Add(variant);
        await db.SaveChangesAsync();

        var offer = SellerOffer.Create(product.Id, variant.Id, companyId, price, null, 1, null, null, null, true, Now);
        db.SellerOffers.Add(offer);
        var inventory = Inventory.Create(offer.Id, companyId, variant.Id, stock, 1, Now);
        db.Inventories.Add(inventory);
        db.InventoryTransactions.Add(InventoryTransaction.ForHold(
            inventory.Id, offer.Id, InventoryTransactionType.StockIn, stock, stock, null, Now, "Opening stock"));
        await db.SaveChangesAsync();
        return (product.Id, variant.Id, offer.Id, inventory.Id);
    }

    private async Task<RequestSeed> CreateRequestAsync(World world, Guid? variantId = null, Guid[]? variantIds = null)
    {
        Guid[] ids = variantIds ?? (variantId is null ? Array.Empty<Guid>() : new[] { variantId.Value });
        var items = new List<QuotationItemInput>();
        if (ids.Length == 0)
        {
            items.Add(new QuotationItemInput("مكيف سبليت", "Split air conditioner", world.CategoryId, 1, null));
        }
        else
        {
            foreach (var id in ids)
            {
                items.Add(new QuotationItemInput("مكيف سبليت", "Split air conditioner", null, 1, null, id));
            }
        }

        await using var provider = BuildProvider(world.CustomerUserId, Now);
        await using var scope = provider.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var detail = await mediator.Send(new CreateQuotationCommand(
            world.PropertyTypeId,
            new QuotationAddressInput("Cairo", "Cairo", "1 Test Street", null, null, null, null),
            [new QuotationRoomInput(world.RoomTypeId, "Living", "Living", items)],
            null,
            null,
            14,
            null,
            null,
            null));

        var roomItems = detail.Rooms.Single().Items;
        return new RequestSeed(
            detail.Summary.Id,
            roomItems[0].Id,
            roomItems.Count > 1 ? roomItems.Skip(1).Select(item => item.Id).ToArray() : null);
    }

    private async Task SubmitAsync(World world, Guid requestId, int expiresInDays = 10, IReadOnlyList<Guid>? companyIds = null)
    {
        await using var provider = BuildProvider(world.CustomerUserId, Now);
        await using var scope = provider.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        await mediator.Send(new SubmitQuotationCommand(
            requestId,
            companyIds ?? world.Companies.Select(company => company.CompanyId).ToArray(),
            null,
            expiresInDays,
            null));

        // Anchor the expiry window to database time so the tests never depend on the wall date.
        await using var fix = fixture.CreateContext();
        await fix.Database.ExecuteSqlRawAsync(
            "UPDATE quotation_requests SET expires_at = now() + make_interval(days => {0}) WHERE id = {1}",
            expiresInDays,
            requestId);
    }

    private async Task<QuotationOfferDetailDto> CreateOfferAsync(
        World world,
        int companyIndex,
        Guid requestId,
        Guid itemId,
        decimal unitPrice,
        decimal discount = 0m,
        decimal shipping = 0m,
        Guid? variantId = null,
        DateTimeOffset? validUntil = null,
        IReadOnlyList<(Guid ItemId, decimal UnitPrice, Guid? VariantId)>? extraLines = null)
    {
        var company = world.Companies[companyIndex];
        var offerItems = new List<QuotationOfferItemInput>
        {
            new(itemId, unitPrice, 1, null, null, null, null, variantId, null),
        };
        if (extraLines is not null)
        {
            offerItems.AddRange(extraLines.Select(line => new QuotationOfferItemInput(
                line.ItemId, line.UnitPrice, 1, null, null, null, null, line.VariantId, null)));
        }

        await using var provider = BuildProvider(company.VendorUserId, Now, company.CompanyId);
        await using var scope = provider.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var created = await mediator.Send(new CreateQuotationOfferCommand(
            requestId,
            offerItems,
            discount,
            shipping,
            2,
            true,
            validUntil ?? Now.AddDays(5),
            "terms ar",
            "terms en",
            true));

        // Keep the offer validity anchored to database time (the accept and expiry use it).
        await using var fix = fixture.CreateContext();
        await fix.Database.ExecuteSqlRawAsync(
            "UPDATE quotation_offers SET valid_until = now() + interval '5 days' WHERE id = {0}", created.Detail.Id);
        return created.Detail;
    }

    private async Task<AssignAttempt> AssignAsync(World world, Guid adminUserId, Guid requestId, Guid[] companyIds)
    {
        await using var provider = BuildProvider(adminUserId, Now, null, RoleCodes.Admin);
        try
        {
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var result = await mediator.Send(new AssignQuotationCommand(requestId, companyIds));
            return new AssignAttempt(true, result, null);
        }
        catch (AppException exception)
        {
            return new AssignAttempt(false, null, exception.Code);
        }
    }

    private async Task<WriteAttempt> ReviseAsync(
        World world, int companyIndex, Guid offerId, Guid requestId, Guid itemId, decimal newPrice, string ifMatch)
    {
        var company = world.Companies[companyIndex];
        await using var provider = BuildProvider(company.VendorUserId, Now, company.CompanyId);
        try
        {
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var result = await mediator.Send(new PatchQuotationOfferCommand(
                offerId,
                [new QuotationOfferItemInput(itemId, newPrice, 1, null, null, null, null, null, null)],
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                ifMatch));
            return new WriteAttempt(true, result.Detail, null, null);
        }
        catch (AppException exception)
        {
            return new WriteAttempt(false, null, exception.Code, exception.Message);
        }
        catch (Exception exception)
        {
            return new WriteAttempt(false, null, "UNEXPECTED", exception.Message);
        }
    }

    private async Task<AcceptAttempt> AcceptAsync(
        World world, Guid requestId, Guid offerId, int offerVersion, decimal expectedTotal, string key, DateTimeOffset? now = null)
    {
        await using var provider = BuildProvider(world.CustomerUserId, now ?? Now);
        try
        {
            await using var scope = provider.CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var result = await mediator.Send(new AcceptOfferCommand(
                requestId, offerId, offerVersion, expectedTotal, null, true, key));
            return new AcceptAttempt(true, result, null, null);
        }
        catch (AppException exception)
        {
            return new AcceptAttempt(false, null, exception.Code, exception.Message);
        }
        catch (Exception exception)
        {
            return new AcceptAttempt(false, null, "UNEXPECTED", exception.Message);
        }
    }

    private async Task<string> OfferEtagAsync(Guid offerId)
    {
        await using var db = fixture.CreateContext();
        var offer = await db.QuotationOffers.AsNoTracking().SingleAsync(row => row.Id == offerId);
        return QuotationEtag.Format(offer.VersionToken);
    }

    private sealed record World(
        Guid PropertyTypeId,
        Guid RoomTypeId,
        Guid CategoryId,
        Guid CustomerUserId,
        Guid CustomerProfileId,
        List<CompanySeed> Companies);

    private sealed record CompanySeed(Guid CompanyId, Guid VendorUserId);

    private sealed record RequestSeed(Guid RequestId, Guid ItemId, Guid[]? ExtraItemIds);

    private sealed record AcceptAttempt(bool Ok, AcceptOfferResultDto? Body, string? Code, string? Error);

    private sealed record WriteAttempt(bool Ok, QuotationOfferDetailDto? Body, string? Code, string? Error);

    private sealed record AssignAttempt(bool Ok, QuotationDetailDto? Body, string? Code);

    private static class StatusCodes
    {
        public const int Created = 201;
    }

    private sealed class TestQuotationSettings : IQuotationSettings
    {
        public int DefaultExpiresInDays => 14;
        public int MaxExpiresInDays => 60;
        public int PdfTokenTtlSeconds => 120;
        public string PdfSecret => "s9-test-secret-not-for-production";
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class S9Caller(Guid userId, Guid? companyId, string? roleCode) : ICallerContextAccessor
    {
        public CallerContext? Caller { get; } = Build(userId, companyId, roleCode);

        private static CallerContext Build(Guid userId, Guid? companyId, string? roleCode)
        {
            if (roleCode == RoleCodes.Admin)
            {
                return new CallerContext(
                    userId, Guid.NewGuid(), RoleCodes.Admin, [RoleCodes.Admin],
                    Permissions.ForRoles([RoleCodes.Admin]), null, null);
            }

            if (companyId is { } id)
            {
                return new CallerContext(
                    userId, Guid.NewGuid(), RoleCodes.Vendor, [RoleCodes.Vendor],
                    Permissions.ForRoles([RoleCodes.Vendor]).Concat(Permissions.ForCompanyContext()).ToArray(),
                    id, CompanyMembershipRole.Owner);
            }

            return new CallerContext(
                userId, Guid.NewGuid(), RoleCodes.Customer, [RoleCodes.Customer],
                Permissions.ForRoles([RoleCodes.Customer]), null, null);
        }
    }
}
