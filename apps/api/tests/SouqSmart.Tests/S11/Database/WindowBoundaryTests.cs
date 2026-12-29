using FluentAssertions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Infrastructure.Persistence.Stores;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// The application-level rate window of the support chat (S11 hardening part 6, Step 1d): the
/// duplicate-message guard refuses a message while the latest identical message is inside
/// `DuplicateMessageWindowSeconds`. The predicate is `CreatedAt &gt;= now - window`, decided on the
/// DATABASE clock, so the window start is inclusive. One microsecond is the smallest timestamp
/// step in `timestamptz`.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class WindowBoundaryTests(S11RealPostgresHost host)
{
    private static readonly TimeSpan Microsecond = TimeSpan.FromTicks(10);

    /// <summary>The default `AfterSales:DuplicateMessageWindowSeconds` is 2 (AfterSalesSettings).</summary>
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task Duplicate_message_window_is_inclusive_at_its_start_on_the_database_clock()
    {
        var now = DateTimeOffset.UtcNow;
        var tag = Guid.NewGuid().ToString("N");
        var user = UserAccount.Register($"window-{tag}@example.com", "hash", "Window", "Test",
            AccountType.Individual, "en", now);
        var conversation = Conversation.Create(ConversationType.Support, null, null, null, user.Id,
            null, null, "Window boundary", now);

        // Whole microseconds, so the three timestamps survive the timestamptz round trip exactly.
        var since = new DateTimeOffset(now.Ticks - (now.Ticks % Microsecond.Ticks), now.Offset)
            .Add(-Window);
        var bodies = new[] { "window-at-start", "window-one-tick-before", "window-one-tick-after" };

        await using (var db = host.CreateContext())
        {
            db.UserAccounts.Add(user);
            db.Conversations.Add(conversation);
            db.Messages.Add(Message.Create(conversation.Id, user.Id, bodies[0], "[]", false, null, null, since));
            db.Messages.Add(Message.Create(conversation.Id, user.Id, bodies[1], "[]", false, null, null,
                since - Microsecond));
            db.Messages.Add(Message.Create(conversation.Id, user.Id, bodies[2], "[]", false, null, null,
                since + Microsecond));
            await db.SaveChangesAsync();
        }

        await using var read = host.CreateContext();
        var store = new AfterSalesStore(read);

        (await store.HasRecentDuplicateMessageAsync(conversation.Id, user.Id, bodies[0], since, default))
            .Should().BeTrue("a message at exactly now - window is inside the window (CreatedAt >= since)");
        (await store.HasRecentDuplicateMessageAsync(conversation.Id, user.Id, bodies[1], since, default))
            .Should().BeFalse("one microsecond before the window start is outside the window");
        (await store.HasRecentDuplicateMessageAsync(conversation.Id, user.Id, bodies[2], since, default))
            .Should().BeTrue("one microsecond inside the window is a duplicate");
    }
}
