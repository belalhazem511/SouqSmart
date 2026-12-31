using System.Reflection;
using System.Runtime.ExceptionServices;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.AfterSales;
using SouqSmart.Application.Features.Support;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S11.Database;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class AfterSalesConcurrencyTests(PostgresFixture fixture)
{
    // The return window is decided on the database clock, so the seed must follow the real
    // clock: a fixed past date made the 14-day window close when the calendar reached it.
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private sealed record World(
        Guid CustomerUserId, Guid CustomerProfileId, Guid CompanyId, Guid ProductId,
        Guid OrderId, Guid ItemId, Guid FileId, Guid StaffUserId);

    [Fact]
    public async Task Proof1_parallel_returns_never_exceed_the_ordered_quantity()
    {
        var world = await SeedAsync(quantity: 2, deliveredDaysAgo: 1);
        using var barrier = new Barrier(2);
        var attempts = await Task.WhenAll(
            Task.Run(async () => { barrier.SignalAndWait(); return await CreateReturnAsync(world, 2); }),
            Task.Run(async () => { barrier.SignalAndWait(); return await CreateReturnAsync(world, 2); }));

        attempts.Count(a => a.Ok).Should().Be(1, "only one return can take the two delivered units");
        attempts.Single(a => !a.Ok).Code.Should().Be(ErrorCodes.ReturnQuantityExceeded);
        await using var db = fixture.CreateContext();
        var returned = await db.ReturnItems.Where(i => i.OrderItemId == world.ItemId).SumAsync(i => i.Quantity);
        returned.Should().Be(2);
        (await db.ReturnRequests.CountAsync(r => r.OrderId == world.OrderId)).Should().Be(1);
    }

    [Fact]
    public async Task Return_is_refused_when_the_configured_window_has_closed()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 30);
        var attempt = await CreateReturnAsync(world, 1);
        attempt.Ok.Should().BeFalse();
        attempt.Code.Should().Be(ErrorCodes.ReturnWindowClosed);
    }

    [Fact]
    public async Task Return_transition_has_one_winner_under_parallel_conditional_updates()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        var created = await CreateReturnAsync(world, 1);
        created.Ok.Should().BeTrue();
        var id = created.ReturnId!.Value;

        using var barrier = new Barrier(2);
        var results = await Task.WhenAll(
            Task.Run(async () =>
            {
                barrier.SignalAndWait();
                await using var scope = BuildProvider(world.StaffUserId, RoleCodes.Admin).CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<IAfterSalesStore>();
                return await store.TransitionReturnAsync(id, "Requested", "Approved", Now, null, CancellationToken.None);
            }),
            Task.Run(async () =>
            {
                barrier.SignalAndWait();
                await using var scope = BuildProvider(world.StaffUserId, RoleCodes.Admin).CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<IAfterSalesStore>();
                return await store.TransitionReturnAsync(id, "Requested", "Approved", Now, null, CancellationToken.None);
            }));

        results.Count(r => r).Should().Be(1, "the conditional status update lets exactly one transition win");
        await using var db = fixture.CreateContext();
        (await db.ReturnRequests.SingleAsync(r => r.Id == id)).Status.Should().Be(ReturnRequestStatus.Approved);
        (await db.AuditLogs.CountAsync(a => a.Action == "ReturnRequested" && a.EntityId == id.ToString())).Should().Be(1);
    }

    [Fact]
    public async Task Review_is_unique_per_delivered_item_and_updates_the_product_aggregate()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        var first = await CreateReviewAsync(world, 5);
        first.Ok.Should().BeTrue();
        var duplicate = await CreateReviewAsync(world, 1);
        duplicate.Ok.Should().BeFalse();
        duplicate.Code.Should().Be(ErrorCodes.ReviewAlreadySubmitted);

        await using var db = fixture.CreateContext();
        (await db.Reviews.CountAsync(r => r.OrderItemId == world.ItemId)).Should().Be(1);
        var product = await db.Products.AsNoTracking().SingleAsync(p => p.Id == world.ProductId);
        product.RatingCount.Should().Be(1);
        product.RatingAverage.Should().Be(5m);
    }

    [Fact]
    public async Task Parallel_messages_keep_the_unread_counter_consistent()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        var (ticketId, conversationId) = await CreateTicketAsync(world);
        using var barrier = new Barrier(10);
        var tasks = Enumerable.Range(0, 10).Select(i => Task.Run(async () =>
        {
            barrier.SignalAndWait();
            return await SendMessageAsync(world, RoleCodes.Customer, conversationId, $"message number {i}", null, false);
        })).ToArray();
        var results = await Task.WhenAll(tasks);
        results.Should().OnlyContain(r => r.Ok);

        await using var db = fixture.CreateContext();
        var conversation = await db.Conversations.AsNoTracking().SingleAsync(c => c.Id == conversationId);
        (await db.Messages.CountAsync(m => m.ConversationId == conversationId)).Should().Be(11);
        conversation.StaffUnreadCount.Should().Be(11, "the first message plus ten parallel messages must all count");
        var ticket = await db.SupportTickets.AsNoTracking().SingleAsync(t => t.Id == ticketId);
        ticket.LastMessageAt.Should().NotBeNull();
        ticket.Status.Should().Be(SupportTicketStatus.InProgress);
    }

    [Fact]
    public async Task Message_idempotency_key_returns_the_same_message_and_internal_notes_stay_hidden()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        var (_, conversationId) = await CreateTicketAsync(world);
        var first = await SendMessageAsync(world, RoleCodes.Customer, conversationId, "retry this", "key-1", false);
        first.Ok.Should().BeTrue();
        var replay = await SendMessageAsync(world, RoleCodes.Customer, conversationId, "retry this", "key-1", false);
        replay.Ok.Should().BeTrue();
        replay.Created.Should().BeFalse();
        replay.MessageId.Should().Be(first.MessageId);

        var duplicateBody = await SendMessageAsync(world, RoleCodes.Customer, conversationId, "retry this", null, false);
        duplicateBody.Ok.Should().BeFalse();
        duplicateBody.Code.Should().Be(ErrorCodes.RateLimited);

        var internalNote = await SendMessageAsync(world, RoleCodes.Staff, conversationId, "internal note", null, true);
        internalNote.Ok.Should().BeTrue();

        await using (var scope = BuildProvider(world.CustomerUserId, RoleCodes.Customer).CreateAsyncScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var page = await mediator.Send(new ListMessagesQuery(conversationId, null, 50, null));
            page.Data.Should().NotContain(m => m.IsInternal);
        }

        await using (var scope = BuildProvider(world.StaffUserId, RoleCodes.Staff).CreateAsyncScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var page = await mediator.Send(new ListMessagesQuery(conversationId, null, 50, null));
            page.Data.Should().Contain(m => m.IsInternal);
        }
    }

    [Fact]
    public async Task Idempotency_key_is_scoped_to_sender_and_covers_body_and_internal_flag()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        var (_, conversationId) = await CreateTicketAsync(world);

        var internalNote = await SendMessageAsync(world, RoleCodes.Staff, conversationId, "secret internal note", "shared-key", true);
        internalNote.Ok.Should().BeTrue();
        internalNote.Created.Should().BeTrue();

        // Same key from the customer: a different message, no replay of the staff note.
        var customerMessage = await SendMessageAsync(world, RoleCodes.Customer, conversationId, "hello from customer", "shared-key", false);
        customerMessage.Ok.Should().BeTrue();
        customerMessage.Created.Should().BeTrue();
        customerMessage.MessageId.Should().NotBeNull();
        customerMessage.MessageId!.Value.Should().NotBe(internalNote.MessageId!.Value);

        // Same sender + key + payload replays; a different payload is a conflict.
        var staffReplay = await SendMessageAsync(world, RoleCodes.Staff, conversationId, "secret internal note", "shared-key", true);
        staffReplay.Ok.Should().BeTrue();
        staffReplay.Created.Should().BeFalse();
        staffReplay.MessageId.Should().Be(internalNote.MessageId!.Value);
        var differentBody = await SendMessageAsync(world, RoleCodes.Staff, conversationId, "changed internal note", "shared-key", true);
        differentBody.Ok.Should().BeFalse();
        differentBody.Code.Should().Be(ErrorCodes.Conflict);

        await using (var db = fixture.CreateContext())
        {
            (await db.Messages.CountAsync(m => m.ConversationId == conversationId && m.ClientKey == "shared-key")).Should().Be(2);
            (await db.Messages.CountAsync(m => m.ConversationId == conversationId && m.IsInternal)).Should().Be(1);
        }

        // The customer never sees the internal note through the message list.
        await using (var scope = BuildProvider(world.CustomerUserId, RoleCodes.Customer).CreateAsyncScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var page = await mediator.Send(new ListMessagesQuery(conversationId, null, 50, null));
            page.Data.Should().NotContain(m => m.IsInternal || m.Body.Contains("secret internal note"));
            page.Data.Should().Contain(m => m.Id == customerMessage.MessageId);
        }
    }

    [Fact]
    public async Task Twenty_concurrent_sends_with_the_same_key_create_one_message()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        var (_, conversationId) = await CreateTicketAsync(world);
        const string body = "same key concurrent message";
        using var barrier = new Barrier(20);
        var tasks = Enumerable.Range(0, 20).Select(_ => Task.Run(async () =>
        {
            barrier.SignalAndWait();
            return await SendMessageAsync(world, RoleCodes.Customer, conversationId, body, "concurrent-key", false);
        })).ToArray();
        var results = await Task.WhenAll(tasks);

        results.Should().OnlyContain(r => r.Ok);
        results.Select(r => r.MessageId).Distinct().Should().ContainSingle();
        results.Count(r => r.Created).Should().Be(1);
        await using var db = fixture.CreateContext();
        (await db.Messages.CountAsync(m => m.ConversationId == conversationId && m.ClientKey == "concurrent-key")).Should().Be(1);
    }

    [Fact]
    public async Task Message_text_rules_count_characters_and_reject_control_and_bidi_characters()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        var (_, conversationId) = await CreateTicketAsync(world);

        static string Arabic(int n) => new('\u0627', n);
        var ok5000 = await SendMessageAsync(world, RoleCodes.Customer, conversationId, Arabic(5000), "ar-5000", false);
        ok5000.Ok.Should().BeTrue("5000 Arabic characters is within the limit (characters, not bytes)");
        var tooLong = await SendMessageAsync(world, RoleCodes.Customer, conversationId, Arabic(5001), "ar-5001", false);
        tooLong.Ok.Should().BeFalse();
        tooLong.Code.Should().Be(ErrorCodes.ValidationError);

        var control = await SendMessageAsync(world, RoleCodes.Customer, conversationId, "bad\u0007char", "ctl", false);
        control.Code.Should().Be(ErrorCodes.ValidationError);
        var bidi = await SendMessageAsync(world, RoleCodes.Customer, conversationId, "abc\u202Edef", "bidi", false);
        bidi.Code.Should().Be(ErrorCodes.ValidationError);
        var isolate = await SendMessageAsync(world, RoleCodes.Customer, conversationId, "abc\u2066def", "iso", false);
        isolate.Code.Should().Be(ErrorCodes.ValidationError);
        var html = await SendMessageAsync(world, RoleCodes.Customer, conversationId, "<b>bold</b>", "html", false);
        html.Code.Should().Be(ErrorCodes.ValidationError);

        var joiners = await SendMessageAsync(world, RoleCodes.Customer, conversationId, "\u0645\u06CC\u200C\u062E\u0648\u0627\u0647\u0645\u200D", "joiners", false);
        joiners.Ok.Should().BeTrue("legitimate Arabic joiners U+200C and U+200D are kept");
        var newline = await SendMessageAsync(world, RoleCodes.Customer, conversationId, "line one\nline two\tindented", "newline", false);
        newline.Ok.Should().BeTrue("newline and tab are allowed");
    }

    [Fact]
    public async Task Conversation_read_clears_only_the_callers_own_unread_counter()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        var (_, conversationId) = await CreateTicketAsync(world);
        (await SendMessageAsync(world, RoleCodes.Staff, conversationId, "staff public reply", null, false)).Ok.Should().BeTrue();
        (await SendMessageAsync(world, RoleCodes.Customer, conversationId, "customer follow up", null, false)).Ok.Should().BeTrue();

        await using (var db = fixture.CreateContext())
        {
            var row = await db.Conversations.AsNoTracking().SingleAsync(c => c.Id == conversationId);
            row.CustomerUnreadCount.Should().Be(1);
            row.StaffUnreadCount.Should().Be(2);
        }

        await using (var scope = BuildProvider(world.CustomerUserId, RoleCodes.Customer).CreateAsyncScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var dto = await mediator.Send(new MarkConversationReadCommand(conversationId));
            dto.UnreadCount.Should().Be(0);
        }
        await using (var db = fixture.CreateContext())
        {
            var row = await db.Conversations.AsNoTracking().SingleAsync(c => c.Id == conversationId);
            row.CustomerUnreadCount.Should().Be(0, "the customer read their own side");
            row.StaffUnreadCount.Should().Be(2, "the staff counter is not touched by a customer read");
        }

        await using (var scope = BuildProvider(world.StaffUserId, RoleCodes.Staff).CreateAsyncScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var dto = await mediator.Send(new MarkConversationReadCommand(conversationId));
            dto.UnreadCount.Should().Be(0);
        }
        await using (var db = fixture.CreateContext())
        {
            var row = await db.Conversations.AsNoTracking().SingleAsync(c => c.Id == conversationId);
            row.StaffUnreadCount.Should().Be(0);
            row.CustomerUnreadCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task Return_workflow_decisions_and_inspection_use_the_single_transition_and_gate_money()
    {
        var world = await SeedAsync(quantity: 2, deliveredDaysAgo: 1);
        var created = await CreateReturnAsync(world, 2);
        created.Ok.Should().BeTrue();
        var id = created.ReturnId!.Value;

        async Task<T> As<T>(Guid userId, string role, Func<IMediator, Task<T>> action)
        {
            await using var scope = BuildProvider(userId, role).CreateAsyncScope();
            return await action(scope.ServiceProvider.GetRequiredService<IMediator>());
        }
        async Task<string?> CodeOf(Func<Task> action)
        {
            try { await action(); return null; }
            catch (AppException exception) { return exception.Code; }
        }

        // A customer cannot approve; an admin approves once.
        (await CodeOf(() => As(world.CustomerUserId, RoleCodes.Customer, m => m.Send(new ApproveReturnCommand(id))))).Should().Be(ErrorCodes.Forbidden);
        var approved = await As(world.StaffUserId, RoleCodes.Admin, m => m.Send(new ApproveReturnCommand(id)));
        approved.Summary.Status.Should().Be("Approved");
        (await CodeOf(() => As(world.StaffUserId, RoleCodes.Admin, m => m.Send(new ApproveReturnCommand(id))))).Should().Be(ErrorCodes.IllegalStateTransition);

        // Customer shipment moves Approved -> AwaitingShipment -> InTransit in one transaction.
        var shipped = await As(world.CustomerUserId, RoleCodes.Customer, m => m.Send(new ShipReturnCommand(id, "Carrier", "TRACK-1")));
        shipped.Summary.Status.Should().Be("InTransit");
        var received = await As(world.StaffUserId, RoleCodes.Admin, m => m.Send(new ReceiveReturnCommand(id)));
        received.Summary.Status.Should().Be("Received");

        // Accepting the inspection would create a refund: gated with POLICY_TBD and no state change.
        (await CodeOf(() => As(world.StaffUserId, RoleCodes.Admin, m => m.Send(new InspectReturnCommand(id, "Good", true, null))))).Should().Be(ErrorCodes.PolicyTbd);
        await using (var db = fixture.CreateContext())
        {
            (await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == id)).Status.Should().Be(ReturnRequestStatus.Received);
            (await db.Refunds.CountAsync()).Should().Be(0, "no Refund row is created by a return transition");
        }

        // Rejecting the condition moves Received -> Inspecting -> Rejected.
        (await CodeOf(() => As(world.StaffUserId, RoleCodes.Admin, m => m.Send(new InspectReturnCommand(id, "Damaged", false, ""))))).Should().Be(ErrorCodes.ValidationError);
        var rejected = await As(world.StaffUserId, RoleCodes.Admin, m => m.Send(new InspectReturnCommand(id, "Damaged", false, "Condition not accepted")));
        rejected.Summary.Status.Should().Be("Rejected");
        await using (var db = fixture.CreateContext())
        {
            var audits = await db.AuditLogs.AsNoTracking().Where(a => a.EntityId == id.ToString()).Select(a => a.Action).ToListAsync();
            audits.Should().Contain("ReturnApproved").And.Contain("ReturnShipped").And.Contain("ReturnReceived").And.Contain("ReturnInspectionRejected");
            (await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == id)).ApprovedAt.Should().NotBeNull();
        }
    }

    [Fact]
    public async Task Review_is_refused_for_a_fully_returned_item()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        var returned = await CreateReturnAsync(world, 1);
        returned.Ok.Should().BeTrue();

        // The only delivered unit is now inside a return: the item is no longer reviewable
        // (a refunded item or a fully returned one must not be reviewed).
        var attempt = await CreateReviewAsync(world, 5);
        attempt.Ok.Should().BeFalse();
        attempt.Code.Should().Be(ErrorCodes.ReviewNotEligible);

        await using var db = fixture.CreateContext();
        (await db.Reviews.CountAsync(r => r.OrderItemId == world.ItemId)).Should().Be(0);
    }

    [Fact]
    public async Task Ship_return_is_atomic_when_the_second_move_fails()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        var created = await CreateReturnAsync(world, 1);
        created.Ok.Should().BeTrue();
        var id = created.ReturnId!.Value;
        await using (var scope = BuildProvider(world.StaffUserId, RoleCodes.Admin).CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new ApproveReturnCommand(id));
        }

        // A store whose second ship move (AwaitingShipment -> InTransit) fails: the first move
        // (Approved -> AwaitingShipment) must roll back with it, so no partial status is left.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddScoped(_ => fixture.CreateContext());
        services.AddScoped<AfterSalesStore>();
        services.AddScoped<IAfterSalesStore>(sp => FailingTransitionProxy.Create(sp.GetRequiredService<AfterSalesStore>(), "InTransit"));
        services.AddScoped<IFileAssetStore, FileAssetStore>();
        services.AddSingleton<ICallerContextAccessor>(_ => new TestCaller(world.CustomerUserId, RoleCodes.Customer));
        services.AddSingleton<TimeProvider>(new FixedClock(Now));
        services.AddSingleton<IAfterSalesSettings>(new Settings());
        await using (var provider = services.BuildServiceProvider())
        await using (var scope = provider.CreateAsyncScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var act = async () => await mediator.Send(new ShipReturnCommand(id, "Carrier", "TRACK-FAIL"));
            await act.Should().ThrowAsync<InvalidOperationException>();
        }

        await using var db = fixture.CreateContext();
        var row = await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == id);
        row.Status.Should().Be(ReturnRequestStatus.Approved, "the first move must not survive the failed second move");
        (await db.AuditLogs.CountAsync(a => a.EntityId == id.ToString() && a.Action == "ReturnShipped")).Should().Be(0);
    }

    [Fact]
    public async Task Parallel_ticket_creation_assigns_unique_sequential_numbers()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        const int count = 8;
        using var barrier = new Barrier(count);
        var results = await Task.WhenAll(Enumerable.Range(0, count).Select(i => Task.Run(async () =>
        {
            barrier.SignalAndWait();
            try
            {
                await using var scope = BuildProvider(world.CustomerUserId, RoleCodes.Customer).CreateAsyncScope();
                var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
                var detail = await mediator.Send(new CreateTicketCommand($"Parallel ticket {i}", "Other", $"Description {i}", null, null, "Normal"));
                return (Ok: true, Reference: detail.Ticket.Reference, Code: (string?)null);
            }
            catch (AppException exception)
            {
                return (Ok: false, Reference: string.Empty, Code: exception.Code);
            }
        })).ToArray());

        results.Should().OnlyContain(r => r.Ok, "distinct subjects avoid the duplicate-ticket window, so every creation succeeds");
        var references = results.Select(r => r.Reference).ToArray();
        references.Distinct().Should().HaveCount(count, "each ticket gets its own number from the sequence");
        await using var db = fixture.CreateContext();
        (await db.SupportTickets.CountAsync(t => references.Contains(t.TicketNumber))).Should().Be(count);
    }

    [Fact]
    public async Task Return_reject_and_cancel_are_limited_to_allowed_states_and_actor()
    {
        var world = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        var first = await CreateReturnAsync(world, 1);
        var firstId = first.ReturnId!.Value;
        await using (var scope = BuildProvider(world.StaffUserId, RoleCodes.Admin).CreateAsyncScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var rejected = await mediator.Send(new RejectReturnCommand(firstId, "Outside policy"));
            rejected.Summary.Status.Should().Be("Rejected");
        }

        var secondWorld = await SeedAsync(quantity: 1, deliveredDaysAgo: 1);
        var second = await CreateReturnAsync(secondWorld, 1);
        var secondId = second.ReturnId!.Value;

        // Another customer cannot cancel.
        try
        {
            await using var scope = BuildProvider(world.CustomerUserId, RoleCodes.Customer).CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new CancelReturnCommand(secondId));
            throw new Xunit.Sdk.XunitException("a foreign customer must not cancel");
        }
        catch (NotFoundException) { }

        await using (var scope = BuildProvider(secondWorld.CustomerUserId, RoleCodes.Customer).CreateAsyncScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var cancelled = await mediator.Send(new CancelReturnCommand(secondId));
            cancelled.Summary.Status.Should().Be("Cancelled");
        }
        await using (var db = fixture.CreateContext())
        {
            (await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == secondId)).Status.Should().Be(ReturnRequestStatus.Cancelled);
        }
    }

    private ServiceProvider BuildProvider(Guid userId, string role)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddScoped(_ => fixture.CreateContext());
        services.AddScoped<IAfterSalesStore, AfterSalesStore>();
        services.AddScoped<IFileAssetStore, FileAssetStore>();
        services.AddSingleton<ICallerContextAccessor>(_ => new TestCaller(userId, role));
        services.AddSingleton<TimeProvider>(new FixedClock(Now));
        services.AddSingleton<IAfterSalesSettings>(new Settings());
        return services.BuildServiceProvider();
    }

    private async Task<World> SeedAsync(int quantity, int deliveredDaysAgo)
    {
        await using var db = fixture.CreateContext();
        var tag = Guid.NewGuid().ToString("N");
        var customer = UserAccount.Register($"s11-{tag}@example.com", "hash", "Customer", "One", AccountType.Individual, "en", Now);
        db.UserAccounts.Add(customer);
        var profile = CustomerProfile.Create(customer.Id, "Customer", "One", Now);
        db.CustomerProfiles.Add(profile);
        var staff = UserAccount.Register($"s11-staff-{tag}@example.com", "hash", "Staff", "One", AccountType.Individual, "en", Now);
        db.UserAccounts.Add(staff);
        db.UserRoles.Add(UserRole.Assign(staff.Id, RolesSeed.IdFor(RoleCodes.Staff), Now));
        db.UserRoles.Add(UserRole.Assign(staff.Id, RolesSeed.IdFor(RoleCodes.Admin), Now));

        var companyType = CompanyType.Create(Guid.NewGuid(), $"s11-type-{tag}"[..20], "بائع", "Seller");
        db.CompanyTypes.Add(companyType);
        var company = Company.CreateDraft($"s11-co-{tag}"[..24], "بائع", $"Seller {tag[..8]}", "بائع", $"Seller {tag[..8]}",
            companyType.Id, $"s11-co-{tag}@example.com", "+201000000001", null, null, Now);
        db.Companies.Add(company);

        var category = Category.Create(null, $"cat-{tag}"[..30], "تصنيف", "Category", null, null, null, 0, Now);
        db.Categories.Add(category);
        var product = Product.Create($"prod-{tag}", "منتج", $"Product {tag[..8]}", "وصف", "Short", "وصف كامل", "Full description", null, category.Id, company.Id, Now);
        db.Products.Add(product);
        var variant = ProductVariant.Create(product.Id, $"SKU-{tag}"[..20], "افتراضي", "Default", null, null, null, null, null, null, true, Now);
        db.ProductVariants.Add(variant);
        product.Publish(true, true, Now);

        var deliveredAt = Now.AddDays(-deliveredDaysAgo);
        var order = Order.Create($"SS11-{tag}"[..16], customer.Id, profile.Id, "EGP", 100m * quantity, 0m, 0m, 0m, 100m * quantity,
            null, null, "{}", null, null, null, deliveredAt);
        order.SetStatus(OrderStatus.Delivered, deliveredAt);
        var vendorOrder = VendorOrder.Create(order.Id, company.Id, $"VO11-{tag}"[..16], "EGP", 100m * quantity, 0m, 0m, 0m, 0m, 100m * quantity, 100m * quantity, deliveredAt);
        vendorOrder.SetStatus(VendorOrderStatus.Delivered, deliveredAt);
        var item = OrderItem.Create(order.Id, vendorOrder.Id, null, product.Id, variant.Id, "منتج", "Product", "افتراضي", "Default",
            $"SKU-{tag}"[..20], "{}", 100m, quantity, 0m, null, 0m, null, 0m, 100m * quantity, "EGP");
        var file = FileAsset.Declare(customer.Id, "ReturnEvidence", "evidence.jpg", "image/jpeg", 1024, Now);

        db.Orders.Add(order);
        db.VendorOrders.Add(vendorOrder);
        db.OrderItems.Add(item);
        db.FileAssets.Add(file);
        await db.SaveChangesAsync();
        return new World(customer.Id, profile.Id, company.Id, product.Id, order.Id, item.Id, file.Id, staff.Id);
    }

    private async Task<ReturnAttempt> CreateReturnAsync(World world, int quantity)
    {
        try
        {
            await using var scope = BuildProvider(world.CustomerUserId, RoleCodes.Customer).CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var detail = await mediator.Send(new CreateReturnCommand(world.OrderId,
                [new CreateReturnItemInput(world.ItemId, quantity, "Damaged", "Arrived damaged", null)],
                [world.FileId], "Refund", null));
            return new ReturnAttempt(true, detail.Summary.Id, null);
        }
        catch (AppException exception)
        {
            return new ReturnAttempt(false, null, exception.Code);
        }
    }

    private async Task<ReviewAttempt> CreateReviewAsync(World world, int rating)
    {
        try
        {
            await using var scope = BuildProvider(world.CustomerUserId, RoleCodes.Customer).CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var dto = await mediator.Send(new CreateReviewCommand(world.ItemId, rating, "Great", "Works well", null, true));
            return new ReviewAttempt(true, dto.Id, null);
        }
        catch (AppException exception)
        {
            return new ReviewAttempt(false, null, exception.Code);
        }
    }

    private async Task<(Guid TicketId, Guid ConversationId)> CreateTicketAsync(World world)
    {
        await using var scope = BuildProvider(world.CustomerUserId, RoleCodes.Customer).CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var detail = await mediator.Send(new CreateTicketCommand("Order problem", "Order", "The item arrived damaged", world.OrderId, null, "High"));
        return (detail.Ticket.Id, detail.Ticket.ConversationId);
    }

    private async Task<MessageAttempt> SendMessageAsync(World world, string role, Guid conversationId, string body, string? key, bool isInternal)
    {
        try
        {
            var userId = role == RoleCodes.Customer ? world.CustomerUserId : world.StaffUserId;
            await using var scope = BuildProvider(userId, role).CreateAsyncScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var result = await mediator.Send(new SendMessageCommand(conversationId, body, null, isInternal, key));
            return new MessageAttempt(true, result.Message.Id, null, result.Created);
        }
        catch (AppException exception)
        {
            return new MessageAttempt(false, null, exception.Code, false);
        }
    }

    public class FailingTransitionProxy : DispatchProxy
    {
        private IAfterSalesStore _inner = null!;
        private string _failTarget = string.Empty;

        public static IAfterSalesStore Create(IAfterSalesStore inner, string failTarget)
        {
            var proxy = Create<IAfterSalesStore, FailingTransitionProxy>();
            var typed = (FailingTransitionProxy)(object)proxy;
            typed._inner = inner;
            typed._failTarget = failTarget;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod is not null && targetMethod.Name == "TransitionReturnAsync"
                && args is { Length: > 2 } && args[2] is string target && target == _failTarget)
            {
                throw new InvalidOperationException("simulated failure of the second ship move");
            }

            try
            {
                return targetMethod!.Invoke(_inner, args);
            }
            catch (TargetInvocationException exception) when (exception.InnerException is not null)
            {
                ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
                throw;
            }
        }
    }

    private sealed record ReturnAttempt(bool Ok, Guid? ReturnId, string? Code);
    private sealed record ReviewAttempt(bool Ok, Guid? ReviewId, string? Code);
    private sealed record MessageAttempt(bool Ok, Guid? MessageId, string? Code, bool Created);

    private sealed class Settings : IAfterSalesSettings
    {
        public int ReturnWindowDays => 14;
        public int ReviewEditWindowDays => 30;
        public int DuplicateTicketWindowSeconds => 300;
        public int DuplicateMessageWindowSeconds => 2;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class TestCaller : ICallerContextAccessor
    {
        public TestCaller(Guid userId, string role)
        {
            Caller = role switch
            {
                RoleCodes.Admin => new CallerContext(userId, Guid.NewGuid(), RoleCodes.Admin, [RoleCodes.Admin], Permissions.ForRoles([RoleCodes.Admin]), null, null),
                RoleCodes.Staff => new CallerContext(userId, Guid.NewGuid(), RoleCodes.Staff, [RoleCodes.Staff], Permissions.ForRoles([RoleCodes.Staff]), null, null),
                _ => new CallerContext(userId, Guid.NewGuid(), RoleCodes.Customer, [RoleCodes.Customer], Permissions.ForRoles([RoleCodes.Customer]), null, null),
            };
        }
        public CallerContext? Caller { get; }
    }
}
