using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Security;
using SouqSmart.Tests.S1;
using Errors = SouqSmart.Domain.Localization.ErrorCodes;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// TOTP replay guard atomicity on real PostgreSQL (S11 hardening part 6, Step 2). The guard is
/// ONE conditional UPDATE of user_accounts.two_factor_last_used_step (step must be greater than
/// the stored step). Twenty concurrent requests with the same valid code must give exactly one
/// success; a read-then-write guard lets several requests win.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class TwoFactorAtomicityTests(S11RealPostgresHost host)
{
    private const string Password = "correct horse battery";
    private const string TotpSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
    private const int Parallel = 20;

    private readonly S11RealPostgresHost _host = host;

    private static long StepOf(DateTimeOffset at) => at.ToUnixTimeSeconds() / 30;

    private static string CodeForStep(long step) =>
        S1TestHost.TotpCode(TotpSecret, DateTimeOffset.FromUnixTimeSeconds(step * 30 + 5));

    private static ISecretProtector SecretProtector() =>
        new AesGcmSecretProtector(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:SecretEncryptionKey"] = Convert.ToBase64String(new byte[32]),
            })
            .Build());

    private static string? SessionCookie(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return null;
        }

        foreach (var value in values)
        {
            var part = value.Split(';')[0];
            var index = part.IndexOf('=');

            if (index > 0 && part[..index] == "ss_session")
            {
                return part[(index + 1)..];
            }
        }

        return null;
    }

    private HttpClient ClientForToken(string rawToken)
    {
        var csrf = "csrf-" + Guid.NewGuid().ToString("N");
        var client = _host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = false,
        });
        client.DefaultRequestHeaders.Add("Cookie", $"ss_session={rawToken}; ss_csrf={csrf}");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf);
        client.DefaultRequestHeaders.Add("Origin", S11RealPostgresHost.SpaOrigin);
        return client;
    }

    /// <summary>Seeds a user with a known password. Enrolment state stores the secret without enabling 2FA.</summary>
    private async Task<Guid> SeedUserAsync(string email, bool twoFactorEnabled, bool enrolling, long? lastUsedStep = null)
    {
        await using var db = _host.CreateContext();
        var now = DateTimeOffset.UtcNow;
        var user = UserAccount.Register(email, new Pbkdf2PasswordHasher().Hash(Password), "Test", "Person",
            AccountType.Individual, "en", now);
        user.MarkEmailVerified(now);

        if (twoFactorEnabled || enrolling)
        {
            user.BeginTwoFactorEnrollment(SecretProtector().Protect(TotpSecret), now);
        }

        if (twoFactorEnabled)
        {
            user.EnableTwoFactor(now);
        }

        if (lastUsedStep is not null)
        {
            user.TryConsumeTwoFactorStep(lastUsedStep.Value, now).Should().BeTrue("the seed records a used step");
        }

        db.UserAccounts.Add(user);
        db.UserRoles.Add(UserRole.Assign(user.Id, RolesSeed.IdFor(RoleCodes.Admin), now));
        await db.SaveChangesAsync();
        return user.Id;
    }

    /// <summary>Starts a login for a 2FA account and returns the challenge id. No session is minted.</summary>
    private async Task<Guid> ChallengeAsync(string email)
    {
        var login = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/login",
            new { email, password = Password, requestedMode = (string?)null });
        var text = await login.Content.ReadAsStringAsync();
        login.StatusCode.Should().Be(HttpStatusCode.OK, text);
        var body = JsonDocument.Parse(text).RootElement.Clone();
        body.GetProperty("session").ValueKind.Should().Be(JsonValueKind.Null, "2FA must hold the session back");
        return body.GetProperty("links").GetProperty("challengeId").GetGuid();
    }

    /// <summary>
    /// Seeds pending 2FA challenges directly. A fresh login supersedes earlier challenges of the
    /// same user, so twenty distinct parallel verifications need twenty seeded challenges.
    /// </summary>
    private async Task<Guid[]> SeedChallengesAsync(Guid userId, int count)
    {
        await using var db = _host.CreateContext();
        var now = DateTimeOffset.UtcNow;
        var ids = new Guid[count];

        for (var i = 0; i < count; i++)
        {
            var token = VerificationToken.Issue(userId, VerificationPurpose.TwoFactorChallenge,
                new SessionTokenService().HashVerificationCode(userId, Guid.NewGuid().ToString("N")),
                now, TimeSpan.FromMinutes(5));
            db.VerificationTokens.Add(token);
            ids[i] = token.Id;
        }

        await db.SaveChangesAsync();
        return ids;
    }

    private async Task<string[]> AddSessionsAsync(Guid userId, int count)
    {
        await using var db = _host.CreateContext();
        var now = DateTimeOffset.UtcNow;
        var tokens = new string[count];
        var hasher = new SessionTokenService();

        for (var i = 0; i < count; i++)
        {
            tokens[i] = $"atomic-{Guid.NewGuid():N}";
            db.Sessions.Add(Session.Start(userId, hasher.HashSessionToken(tokens[i]), RoleCodes.Admin, now,
                TimeSpan.FromDays(1), null, "tests"));
        }

        await db.SaveChangesAsync();
        return tokens;
    }

    [Fact]
    public async Task Twenty_concurrent_verifications_of_one_code_mint_exactly_one_session()
    {
        var email = $"atomic-2fa-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, twoFactorEnabled: true, enrolling: false);

        var challenges = await SeedChallengesAsync(userId, Parallel);

        var step = StepOf(DateTimeOffset.UtcNow);
        var code = CodeForStep(step);

        // Start gate: every request is built first, then released together.
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, Parallel).Select(async i =>
        {
            await gate.Task;
            return await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
                new { challengeId = challenges[i], code });
        }).ToArray();
        gate.SetResult();
        var responses = await Task.WhenAll(tasks);

        var winners = responses.Where(r => r.StatusCode == HttpStatusCode.OK).ToArray();
        winners.Should().ContainSingle("a TOTP code can be accepted once, whatever the concurrency");
        SessionCookie(winners[0]).Should().NotBeNull("the one winner receives a session");

        var losers = responses.Where(r => r.StatusCode != HttpStatusCode.OK).ToArray();
        losers.Should().HaveCount(Parallel - 1);
        foreach (var loser in losers)
        {
            loser.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await S11Http.CodeOf(loser)).Should().Be(Errors.TwoFactorInvalid);
            SessionCookie(loser).Should().BeNull();
        }

        await using (var db = _host.CreateContext())
        {
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId))
                .Should().Be(1, "exactly one session row exists for the one winning verification");
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TwoFactorVerified" && a.ActorUserId == userId))
                .Should().Be(1);
            (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId)).TwoFactorLastUsedStep
                .Should().Be(step, "the stored step is the step of the matched code");

            var stored = await db.VerificationTokens.AsNoTracking()
                .Where(t => challenges.Contains(t.Id)).ToArrayAsync();
            stored.Should().HaveCount(Parallel);
            stored.Count(t => t.Status == VerificationTokenStatus.Used).Should().Be(1, "only the winner consumes its challenge");
            // A replay of a VALID code is not a wrong code: it is refused by the step guard but it
            // does not count toward the five-attempt invalidation (Step 4 soak fix).
            stored.Where(t => t.Status != VerificationTokenStatus.Used)
                .Should().OnlyContain(t => t.Status == VerificationTokenStatus.Pending && t.AttemptCount == 0,
                    "a loser with a valid code leaves its challenge pending and uncounted");
        }
    }

    [Fact]
    public async Task Code_from_an_earlier_step_is_refused_and_the_plus_minus_one_window_cannot_reuse_a_consumed_step()
    {
        var email = $"atomic-2fa-steps-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, twoFactorEnabled: true, enrolling: false);
        var hasher = new SessionTokenService();

        // The guard stored step S. The next-step code (S+1) is inside the +1 window and works once.
        var s = StepOf(DateTimeOffset.UtcNow);
        await using (var db = _host.CreateContext())
        {
            var user = await db.UserAccounts.SingleAsync(u => u.Id == userId);
            user.TryConsumeTwoFactorStep(s, DateTimeOffset.UtcNow).Should().BeTrue();
            await db.SaveChangesAsync();
        }

        var earlier = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
            new { challengeId = await ChallengeAsync(email), code = CodeForStep(s - 1) });
        earlier.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a step earlier than the last consumed one is refused");
        (await S11Http.CodeOf(earlier)).Should().Be(Errors.TwoFactorInvalid);

        var same = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
            new { challengeId = await ChallengeAsync(email), code = CodeForStep(s) });
        same.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "the consumed step stays refused");

        var next = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
            new { challengeId = await ChallengeAsync(email), code = CodeForStep(s + 1) });
        next.StatusCode.Should().Be(HttpStatusCode.OK, await next.Content.ReadAsStringAsync());
        var rawToken = SessionCookie(next);
        rawToken.Should().NotBeNull();

        await using (var db = _host.CreateContext())
        {
            (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId)).TwoFactorLastUsedStep
                .Should().Be(s + 1, "consuming the next step moves the guard forward");
            (await db.Sessions.AsNoTracking().CountAsync(x => x.UserId == userId)).Should().Be(1);
        }

        // Window cannot be used again after consumption: S-1, S and S+1 codes are all refused now.
        foreach (var step in new[] { s - 1, s, s + 1 })
        {
            var replay = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
                new { challengeId = await ChallengeAsync(email), code = CodeForStep(step) });
            replay.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "step {0} was already consumed or is earlier", step);
            (await S11Http.CodeOf(replay)).Should().Be(Errors.TwoFactorInvalid);
        }

        await using (var db = _host.CreateContext())
        {
            (await db.Sessions.AsNoTracking().CountAsync(x => x.UserId == userId)).Should().Be(1, "no replay mints a session");
            (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId)).TwoFactorLastUsedStep
                .Should().Be(s + 1, "a refused code never moves the guard");
        }
    }

    [Fact]
    public async Task Two_factor_guard_is_stored_per_account_and_not_shared_between_users()
    {
        var emailA = $"atomic-2fa-a-{Guid.NewGuid():N}@example.com";
        var emailB = $"atomic-2fa-b-{Guid.NewGuid():N}@example.com";
        var userA = await SeedUserAsync(emailA, twoFactorEnabled: true, enrolling: false);
        var userB = await SeedUserAsync(emailB, twoFactorEnabled: true, enrolling: false);

        var step = StepOf(DateTimeOffset.UtcNow);
        var code = CodeForStep(step);

        var a = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
            new { challengeId = await ChallengeAsync(emailA), code });
        a.StatusCode.Should().Be(HttpStatusCode.OK, await a.Content.ReadAsStringAsync());

        var b = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
            new { challengeId = await ChallengeAsync(emailB), code });
        b.StatusCode.Should().Be(HttpStatusCode.OK, "the same code for another account is not a replay");

        var aReplay = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
            new { challengeId = await ChallengeAsync(emailA), code });
        aReplay.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "account A still refuses its own replay");

        await using (var db = _host.CreateContext())
        {
            (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userA)).TwoFactorLastUsedStep.Should().Be(step);
            (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userB)).TwoFactorLastUsedStep.Should().Be(step);
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userA)).Should().Be(1);
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userB)).Should().Be(1);
        }
    }

    [Fact]
    public async Task Twenty_concurrent_verifications_of_one_challenge_with_two_valid_steps_mint_exactly_one_session()
    {
        var email = $"atomic-challenge-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, twoFactorEnabled: true, enrolling: false);

        // The stored step is S-2, so the codes of BOTH S-1 and S are valid and inside the +-1
        // window. The TOTP step guard alone accepts them one after the other; only an atomic
        // consume of the shared challenge can keep the session count at one.
        var s = StepOf(DateTimeOffset.UtcNow);
        await using (var db = _host.CreateContext())
        {
            var user = await db.UserAccounts.SingleAsync(u => u.Id == userId);
            user.TryConsumeTwoFactorStep(s - 2, DateTimeOffset.UtcNow).Should().BeTrue();
            await db.SaveChangesAsync();
        }

        var challenge = (await SeedChallengesAsync(userId, count: 1))[0];

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, Parallel).Select(async i =>
        {
            await gate.Task;
            var code = CodeForStep(i % 2 == 0 ? s : s - 1);
            return await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
                new { challengeId = challenge, code });
        }).ToArray();
        gate.SetResult();
        var responses = await Task.WhenAll(tasks);

        var winners = responses.Where(r => r.StatusCode == HttpStatusCode.OK).ToArray();
        winners.Should().ContainSingle("one challenge mints one session, even with two valid codes");
        SessionCookie(winners[0]).Should().NotBeNull("the one winner receives a session");

        foreach (var loser in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            new[] { HttpStatusCode.Unauthorized, HttpStatusCode.BadRequest }.Should().Contain(loser.StatusCode,
                "a loser is refused by the step guard (401) or by the consumed challenge (400)");
            (await S11Http.CodeOf(loser)).Should().BeOneOf(Errors.TwoFactorInvalid, Errors.CodeInvalidOrExpired);
            SessionCookie(loser).Should().BeNull();
        }

        await using (var db = _host.CreateContext())
        {
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId))
                .Should().Be(1, "exactly one session row exists for one challenge");
            (await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == challenge)).Status
                .Should().Be(VerificationTokenStatus.Used, "the shared challenge is consumed once");
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TwoFactorVerified" && a.ActorUserId == userId))
                .Should().Be(1);
        }
    }

    [Fact]
    public async Task Replays_of_a_valid_code_do_not_burn_the_challenge_for_the_next_valid_code()
    {
        var email = $"atomic-challenge-replay-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, twoFactorEnabled: true, enrolling: false);
        var s = StepOf(DateTimeOffset.UtcNow);

        await using (var db = _host.CreateContext())
        {
            var user = await db.UserAccounts.SingleAsync(u => u.Id == userId);
            user.TryConsumeTwoFactorStep(s, DateTimeOffset.UtcNow).Should().BeTrue();
            await db.SaveChangesAsync();
        }

        var challenge = await ChallengeAsync(email);

        // Twelve replays of the consumed step are each refused, but a valid code that only lost
        // a race is not a wrong code: it must not count toward the five-attempt invalidation.
        for (var i = 0; i < 12; i++)
        {
            var replay = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
                new { challengeId = challenge, code = CodeForStep(s) });
            replay.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        await using (var db = _host.CreateContext())
        {
            (await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == challenge)).Status
                .Should().Be(VerificationTokenStatus.Pending, "replays do not invalidate the login challenge");
        }

        var next = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
            new { challengeId = challenge, code = CodeForStep(s + 1) });
        next.StatusCode.Should().Be(HttpStatusCode.OK, await next.Content.ReadAsStringAsync());
        SessionCookie(next).Should().NotBeNull();

        await using (var db = _host.CreateContext())
        {
            (await db.Sessions.AsNoTracking().CountAsync(x => x.UserId == userId)).Should().Be(1);
            (await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == challenge)).Status
                .Should().Be(VerificationTokenStatus.Used);
        }
    }

    [Fact]
    public async Task Many_distinct_valid_credentials_on_one_challenge_mint_exactly_one_session()
    {
        var email = $"atomic-challenge-wide-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, twoFactorEnabled: true, enrolling: false);
        var s = StepOf(DateTimeOffset.UtcNow);
        var recoveryCodes = Enumerable.Range(0, Parallel - 2)
            .Select(i => $"RC{i:D2}-AAAA-BBBB")
            .ToArray();

        // Every recovery code is valid, and the stored step is S-2 so the codes of S-1 and S
        // are both valid too. Nineteen requests therefore pass their credential gate instead of
        // two, which makes the race on the shared challenge wide and repeatable. With a
        // read-then-write consume every request that loaded the challenge before the first save
        // mints a session.
        await using (var db = _host.CreateContext())
        {
            foreach (var code in recoveryCodes)
            {
                db.TwoFactorRecoveryCodes.Add(TwoFactorRecoveryCode.Issue(
                    userId, RecoveryCodeGenerator.Hash(userId, code), DateTimeOffset.UtcNow));
            }

            var user = await db.UserAccounts.SingleAsync(u => u.Id == userId);
            user.TryConsumeTwoFactorStep(s - 2, DateTimeOffset.UtcNow).Should().BeTrue();
            await db.SaveChangesAsync();
        }

        var challenge = (await SeedChallengesAsync(userId, count: 1))[0];

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, Parallel).Select(async i =>
        {
            await gate.Task;
            if (i < recoveryCodes.Length)
            {
                return await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/recover-2fa",
                    new { challengeId = challenge, recoveryCode = recoveryCodes[i] });
            }

            var code = CodeForStep(i == recoveryCodes.Length ? s - 1 : s);
            return await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
                new { challengeId = challenge, code });
        }).ToArray();
        gate.SetResult();
        var responses = await Task.WhenAll(tasks);

        var winners = responses.Where(r => r.StatusCode == HttpStatusCode.OK).ToArray();
        winners.Should().ContainSingle("a challenge is single use, whichever valid credential arrives first");
        SessionCookie(winners[0]).Should().NotBeNull();

        foreach (var loser in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            new[] { HttpStatusCode.Unauthorized, HttpStatusCode.BadRequest }.Should().Contain(loser.StatusCode);
            SessionCookie(loser).Should().BeNull();
        }

        await using (var db = _host.CreateContext())
        {
            (await db.Sessions.AsNoTracking().CountAsync(x => x.UserId == userId))
                .Should().Be(1, "one challenge mints one session");
            (await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == challenge)).Status
                .Should().Be(VerificationTokenStatus.Used);
        }
    }

    [Fact]
    public async Task Recovery_code_and_totp_code_on_one_challenge_mint_exactly_one_session()
    {
        var email = $"atomic-challenge-recovery-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, twoFactorEnabled: true, enrolling: false);
        const string recoveryCode = "AAAA-BBBB-CCCC";

        await using (var db = _host.CreateContext())
        {
            db.TwoFactorRecoveryCodes.Add(TwoFactorRecoveryCode.Issue(
                userId, RecoveryCodeGenerator.Hash(userId, recoveryCode), DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }

        var challenge = (await SeedChallengesAsync(userId, count: 1))[0];
        var step = StepOf(DateTimeOffset.UtcNow);
        var code = CodeForStep(step);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, Parallel).Select(async i =>
        {
            await gate.Task;
            return i % 2 == 0
                ? await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
                    new { challengeId = challenge, code })
                : await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/recover-2fa",
                    new { challengeId = challenge, recoveryCode });
        }).ToArray();
        gate.SetResult();
        var responses = await Task.WhenAll(tasks);

        var winners = responses.Where(r => r.StatusCode == HttpStatusCode.OK).ToArray();
        winners.Should().ContainSingle("one challenge mints one session, whichever credential wins");
        SessionCookie(winners[0]).Should().NotBeNull();

        foreach (var loser in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            new[] { HttpStatusCode.Unauthorized, HttpStatusCode.BadRequest }.Should().Contain(loser.StatusCode,
                "a loser is refused by the credential guard (401) or by the consumed challenge (400)");
            (await S11Http.CodeOf(loser)).Should().BeOneOf(Errors.TwoFactorInvalid, Errors.CodeInvalidOrExpired);
            SessionCookie(loser).Should().BeNull();
        }

        await using (var db = _host.CreateContext())
        {
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId))
                .Should().Be(1, "a recovery winner revokes and re-issues, so one session exists at the end");
            (await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == challenge)).Status
                .Should().Be(VerificationTokenStatus.Used, "the shared challenge is consumed once");

            // The credential is consumed before the challenge on purpose, so a wrong code never
            // burns the login challenge. One challenge can therefore consume at most the one
            // credential of the winner and one credential that lost the challenge race; it can
            // never mint a second session.
            var consumedRecoveryCodes = await db.TwoFactorRecoveryCodes.AsNoTracking()
                .CountAsync(c => c.UserId == userId && c.ConsumedAt != null);
            consumedRecoveryCodes.Should().BeLessThanOrEqualTo(1);
            var storedStep = (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId)).TwoFactorLastUsedStep;
            (consumedRecoveryCodes == 1 || storedStep == step).Should().BeTrue(
                "the winning credential is consumed");
        }
    }

    [Fact]
    public async Task Twenty_concurrent_enrolment_confirmations_enable_two_factor_once_and_issue_one_recovery_set()
    {
        var email = $"atomic-enable-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, twoFactorEnabled: false, enrolling: true);
        var tokens = await AddSessionsAsync(userId, Parallel);

        var step = StepOf(DateTimeOffset.UtcNow);
        var code = CodeForStep(step);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = tokens.Select(async rawToken =>
        {
            await gate.Task;
            return await S11Http.SendAsync(ClientForToken(rawToken), HttpMethod.Post, "/api/v1/auth/2fa/enable",
                new { code });
        }).ToArray();
        gate.SetResult();
        var responses = await Task.WhenAll(tasks);

        var winners = responses.Where(r => r.StatusCode == HttpStatusCode.OK).ToArray();
        winners.Should().ContainSingle("the first confirmation enables 2FA once");

        var winnerBody = await S11Http.JsonAsync(winners[0]);
        winnerBody.GetProperty("recoveryCodes").GetArrayLength()
            .Should().Be(RecoveryCodeGenerator.CodeCount, "only the winner receives one recovery set");

        var losers = responses.Where(r => r.StatusCode != HttpStatusCode.OK).ToArray();
        losers.Should().HaveCount(Parallel - 1);
        losers.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Unauthorized || r.StatusCode == HttpStatusCode.Conflict,
            "a loser is refused by the replay guard or sees 2FA already enabled");

        await using (var db = _host.CreateContext())
        {
            var user = await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId);
            user.TwoFactorEnabled.Should().BeTrue();
            user.TwoFactorLastUsedStep.Should().Be(step, "the confirmation consumes the code's step");

            (await db.TwoFactorRecoveryCodes.AsNoTracking().CountAsync(c => c.UserId == userId))
                .Should().Be(RecoveryCodeGenerator.CodeCount, "one recovery set exists, not one per request");
            (await db.TwoFactorRecoveryCodes.AsNoTracking().CountAsync(c => c.UserId == userId && c.ConsumedAt != null))
                .Should().Be(0);

            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TwoFactorEnabled" && a.ActorUserId == userId))
                .Should().Be(1, "one audit row records the single enrolment");

            var sessions = await db.Sessions.AsNoTracking().Where(s => s.UserId == userId).ToArrayAsync();
            sessions.Should().OnlyContain(s => s.RevokedAt != null && s.RevokedReason == Session.RevokedByTwoFactorEnrolment,
                "enrolment ends every session, including the caller's");
        }
    }
}
