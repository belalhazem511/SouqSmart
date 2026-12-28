using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Security;
using SouqSmart.Tests.S1;
using Errors = SouqSmart.Domain.Localization.ErrorCodes;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// Time-boundary audit (S11 hardening part 6, Step 3). Exact boundary rules are asserted on the
/// domain rules with an explicit clock value: one microsecond before the boundary, exactly at it
/// and one microsecond after it. Single-use secrets are also tested with 20 parallel HTTP calls
/// behind a start gate: exactly one success.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class TimeBoundaryAuditTests(S11RealPostgresHost host)
{
    private const string Password = "correct horse battery";
    private const string TotpSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
    private const string RecoveryCode = "ABCDE-FGHIJ";
    private const int Parallel = 20;

    /// <summary>One microsecond: the smallest step a PostgreSQL timestamptz can store.</summary>
    private static readonly TimeSpan Tick = TimeSpan.FromMicroseconds(1);

    private static readonly DateTimeOffset Base = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly S11RealPostgresHost _host = host;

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

    private async Task<Guid> SeedUserAsync(string email, bool verified = true, bool twoFactor = false, bool recoveryCode = false, string[]? roles = null)
    {
        await using var db = _host.CreateContext();
        var now = DateTimeOffset.UtcNow;
        var user = UserAccount.Register(email, new Pbkdf2PasswordHasher().Hash(Password), "Test", "Person",
            AccountType.Individual, "en", now);
        if (verified)
        {
            user.MarkEmailVerified(now);
        }

        if (twoFactor)
        {
            user.BeginTwoFactorEnrollment(SecretProtector().Protect(TotpSecret), now);
            user.EnableTwoFactor(now);
        }

        db.UserAccounts.Add(user);
        foreach (var role in roles ?? [RoleCodes.Customer])
        {
            db.UserRoles.Add(UserRole.Assign(user.Id, RolesSeed.IdFor(role), now));
            if (role == RoleCodes.Customer)
            {
                db.CustomerProfiles.Add(CustomerProfile.Create(user.Id, "Test Person", null, now));
            }
        }

        await db.SaveChangesAsync();

        if (recoveryCode)
        {
            db.TwoFactorRecoveryCodes.Add(
                TwoFactorRecoveryCode.Issue(user.Id, RecoveryCodeGenerator.Hash(user.Id, RecoveryCode), now));
            await db.SaveChangesAsync();
        }

        return user.Id;
    }

    private async Task<Guid> SeedTokenAsync(Guid userId, VerificationPurpose purpose, string code, DateTimeOffset expiresAt)
    {
        await using var db = _host.CreateContext();
        var now = DateTimeOffset.UtcNow;
        var token = VerificationToken.Issue(userId, purpose,
            new SessionTokenService().HashVerificationCode(userId, code), now, TimeSpan.FromHours(1));
        db.VerificationTokens.Add(token);
        await db.SaveChangesAsync();

        // Seed the exact lifetime with a direct UPDATE so the boundary is what the test says.
        await db.VerificationTokens.Where(t => t.Id == token.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, expiresAt));
        return token.Id;
    }

    private async Task<Guid[]> SeedChallengesAsync(Guid userId, int count)
    {
        await using var db = _host.CreateContext();
        var now = DateTimeOffset.UtcNow;
        var ids = new Guid[count];
        for (var i = 0; i < count; i++)
        {
            var token = VerificationToken.Issue(userId, VerificationPurpose.TwoFactorChallenge,
                new SessionTokenService().HashVerificationCode(userId, Guid.NewGuid().ToString("N")), now,
                TimeSpan.FromMinutes(5));
            db.VerificationTokens.Add(token);
            ids[i] = token.Id;
        }

        await db.SaveChangesAsync();
        return ids;
    }

    // ---------------------------------------------------------------------------------------
    // Exact boundary rules (domain, explicit clock value)
    // ---------------------------------------------------------------------------------------

    [Fact]
    public void Session_expiry_boundary_is_exclusive()
    {
        var session = Session.Start(Guid.NewGuid(), "hash", RoleCodes.Customer, Base, TimeSpan.FromHours(1), null, "tests");
        var expires = Base.AddHours(1);

        session.IsActive(expires - Tick).Should().BeTrue("one microsecond before expiry the session is active");
        session.IsActive(expires).Should().BeFalse("at the exact ExpiresAt the session is no longer active (ExpiresAt > now)");
        session.IsActive(expires + Tick).Should().BeFalse();

        var revoked = Session.Start(Guid.NewGuid(), "hash", RoleCodes.Customer, Base, TimeSpan.FromHours(1), null, "tests");
        revoked.Revoke(expires - Tick, Session.RevokedByLogout);
        revoked.IsActive(Base).Should().BeFalse("a revoked session is inactive whatever the clock says");
    }

    [Fact]
    public void Verification_token_expiry_boundary_is_exclusive()
    {
        var token = VerificationToken.Issue(Guid.NewGuid(), VerificationPurpose.EmailVerification, "hash", Base, TimeSpan.FromHours(1));
        var expires = Base.AddHours(1);

        token.IsUsable(expires - Tick).Should().BeTrue();
        token.IsUsable(expires).Should().BeFalse("at the exact ExpiresAt the token is expired (ExpiresAt > now)");
        token.IsUsable(expires + Tick).Should().BeFalse();

        var atBoundary = () => VerificationToken.Issue(Guid.NewGuid(), VerificationPurpose.EmailVerification, "hash", Base, TimeSpan.FromHours(1)).Consume(expires);
        atBoundary.Should().Throw<BadRequestException>("Consume at the exact boundary is refused");

        var used = VerificationToken.Issue(Guid.NewGuid(), VerificationPurpose.EmailVerification, "hash", Base, TimeSpan.FromHours(1));
        used.Consume(expires - Tick);
        used.IsUsable(Base).Should().BeFalse("a consumed token is single use and stays refused before its expiry too");
    }

    [Fact]
    public void Lockout_boundary_is_exclusive()
    {
        var user = UserAccount.Register("lock@example.com", "hash", "Test", "Person", AccountType.Individual, "en", Base);
        for (var i = 0; i < 4; i++)
        {
            user.RecordFailedLogin(Base, 5, TimeSpan.FromMinutes(15));
        }

        user.IsLockedOut(Base).Should().BeFalse("four failures do not lock the account");
        user.RecordFailedLogin(Base, 5, TimeSpan.FromMinutes(15));
        var until = Base.AddMinutes(15);

        user.IsLockedOut(until - Tick).Should().BeTrue("locked one microsecond before LockoutUntil");
        user.IsLockedOut(until).Should().BeFalse("at the exact LockoutUntil the lockout is over (LockoutUntil > now)");
        user.IsLockedOut(until + Tick).Should().BeFalse();
    }

    [Fact]
    public void Reservation_import_job_and_cart_expiry_boundaries_are_inclusive()
    {
        var offerReservation = InventoryReservation.Create(Guid.NewGuid(), Guid.NewGuid(), 1, TimeSpan.FromMinutes(15), null, Base);
        var reservationExpires = Base.AddMinutes(15);
        offerReservation.IsExpired(reservationExpires - Tick).Should().BeFalse();
        offerReservation.IsExpired(reservationExpires).Should().BeTrue("a reservation is expired at the exact boundary (now >= ExpiresAt)");
        offerReservation.IsExpired(reservationExpires + Tick).Should().BeTrue();

        var job = ProductImportJob.Upload(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "csv", Base, TimeSpan.FromHours(1));
        var jobExpires = Base.AddHours(1);
        job.IsExpired(jobExpires - Tick).Should().BeFalse();
        job.IsExpired(jobExpires).Should().BeTrue("an import preview is expired at the exact boundary (now >= ExpiresAt)");
        job.IsExpired(jobExpires + Tick).Should().BeTrue();

        var cart = Cart.CreateForUser(Guid.NewGuid(), Base);
        var cartAction = () => cart.EnsureNotExpired(cart.ExpiresAt);
        cartAction.Should().Throw<BusinessRuleException>("a cart is expired at the exact boundary (ExpiresAt <= now)");
        Cart.CreateForUser(Guid.NewGuid(), Base).EnsureNotExpired(cart.ExpiresAt - Tick);
    }

    // ---------------------------------------------------------------------------------------
    // Expired rows are refused on the real host
    // ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Expired_email_code_and_expired_session_are_refused_on_the_host()
    {
        var email = $"tb-email-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, verified: false);
        await SeedTokenAsync(userId, VerificationPurpose.EmailVerification, "424242", DateTimeOffset.UtcNow.AddSeconds(-1));

        var expired = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-email",
            new { email, code = "424242" });
        expired.StatusCode.Should().Be(HttpStatusCode.BadRequest, "a token one second past its expiry is refused");
        (await S11Http.CodeOf(expired)).Should().Be(Errors.CodeInvalidOrExpired);
        SessionCookie(expired).Should().BeNull();

        await using (var db = _host.CreateContext())
        {
            (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId)).EmailVerifiedAt.Should().BeNull();
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId)).Should().Be(0);
        }

        // A session whose ExpiresAt is in the past does not authenticate.
        var rawToken = $"tb-session-{Guid.NewGuid():N}";
        await using (var db = _host.CreateContext())
        {
            var past = Session.Start(userId, new SessionTokenService().HashSessionToken(rawToken), RoleCodes.Customer,
                DateTimeOffset.UtcNow.AddDays(-2), TimeSpan.FromDays(1), null, "tests");
            db.Sessions.Add(past);
            await db.SaveChangesAsync();
        }

        var csrf = "csrf-" + Guid.NewGuid().ToString("N");
        var client = _host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", $"ss_session={rawToken}; ss_csrf={csrf}");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf);
        (await client.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "a session past its ExpiresAt never authenticates");
    }

    private sealed class FixedClock(DateTimeOffset utcNow) : IClock
    {
        public DateTimeOffset UtcNow => utcNow;
    }

    [Fact]
    public async Task Company_badge_visibility_uses_the_injected_clock_at_the_exact_boundary()
    {
        // The badge filter used DateTimeOffset.UtcNow directly. With the injected clock the
        // boundary is deterministic: ExpiresAt > now is active, at the exact ExpiresAt it is not.
        var (_, companyId) = await _host.CompanyAsync();
        var fixedNow = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var badgeType = Enum.GetValues<CompanyBadgeType>()[0];

        await using (var seed = _host.CreateContext())
        {
            var before = CompanyBadge.Award(companyId, badgeType, fixedNow);
            seed.CompanyBadges.Add(before);
            await seed.SaveChangesAsync();
            await seed.CompanyBadges.Where(b => b.Id == before.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.ExpiresAt, fixedNow - Tick));
        }

        await using var db = _host.CreateContext();
        var store = new SouqSmart.Infrastructure.Persistence.Stores.CompanyStore(db, new FixedClock(fixedNow));

        (await store.ListBadgesAsync([companyId], CancellationToken.None))
            .Should().BeEmpty("one microsecond past the badge expiry and the badge is hidden");

        await db.CompanyBadges.Where(b => b.CompanyId == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.ExpiresAt, fixedNow));
        (await store.ListBadgesAsync([companyId], CancellationToken.None))
            .Should().BeEmpty("at the exact ExpiresAt the badge is hidden (ExpiresAt > now)");

        await db.CompanyBadges.Where(b => b.CompanyId == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.ExpiresAt, fixedNow + Tick));
        (await store.ListBadgesAsync([companyId], CancellationToken.None))
            .Should().ContainSingle("one microsecond before the expiry the badge is visible");
    }

    // ---------------------------------------------------------------------------------------
    // Single-use secrets: 20 parallel uses give exactly one success
    // ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Twenty_concurrent_email_verifications_create_one_session_and_consume_the_token_once()
    {
        var email = $"tb-verify-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, verified: false);
        var tokenId = await SeedTokenAsync(userId, VerificationPurpose.EmailVerification, "424242", DateTimeOffset.UtcNow.AddHours(1));

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, Parallel).Select(async _ =>
        {
            await gate.Task;
            return await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-email",
                new { email, code = "424242" });
        }).ToArray();
        gate.SetResult();
        var responses = await Task.WhenAll(tasks);

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1,
            "one email verification code can be consumed once, whatever the concurrency");
        responses.Where(r => r.StatusCode != HttpStatusCode.OK)
            .Should().OnlyContain(r => r.StatusCode == HttpStatusCode.BadRequest);

        await using (var db = _host.CreateContext())
        {
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId))
                .Should().Be(1, "only the winner creates a session");
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "EmailVerified" && a.ActorUserId == userId))
                .Should().Be(1);
            var token = await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == tokenId);
            token.Status.Should().Be(VerificationTokenStatus.Used);
            token.ConsumedAt.Should().NotBeNull();
            (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId)).EmailVerifiedAt.Should().NotBeNull();
        }
    }

    [Fact]
    public async Task Failed_attempt_never_overwrites_a_consumed_verification_token()
    {
        // Found by the boundary loop (run 49): a loser's RegisterFailedAttempt + SaveChanges
        // could write Status = Invalidated over a token the winner had already consumed as Used.
        var email = $"tb-overwrite-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, verified: false);
        var tokenId = await SeedTokenAsync(userId, VerificationPurpose.EmailVerification, "424242", DateTimeOffset.UtcNow.AddHours(1));

        await using (var db = _host.CreateContext())
        {
            await db.VerificationTokens.Where(t => t.Id == tokenId)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.AttemptCount, 4));
        }

        var first = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-email",
            new { email, code = "424242" });
        first.StatusCode.Should().Be(HttpStatusCode.OK, await first.Content.ReadAsStringAsync());

        // One more failure would reach the attempt limit; it must not rewrite the used token.
        var wrong = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-email",
            new { email, code = "000000" });
        wrong.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S11Http.CodeOf(wrong)).Should().Be(Errors.CodeInvalidOrExpired);

        await using (var db = _host.CreateContext())
        {
            var token = await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == tokenId);
            token.Status.Should().Be(VerificationTokenStatus.Used,
                "a consumed token stays Used; a failed attempt only counts on a Pending token");
            token.ConsumedAt.Should().NotBeNull();
            token.AttemptCount.Should().Be(4, "a failed attempt is not written to a consumed token");
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId)).Should().Be(1);
        }
    }

    [Fact]
    public async Task Twenty_concurrent_password_resets_change_the_password_once_and_consume_the_token_once()
    {
        var email = $"tb-reset-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email);
        var tokenId = await SeedTokenAsync(userId, VerificationPurpose.PasswordReset, "313131", DateTimeOffset.UtcNow.AddHours(1));

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, Parallel).Select(async _ =>
        {
            await gate.Task;
            return await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/reset-password",
                new { email, code = "313131", newPassword = "another long password" });
        }).ToArray();
        gate.SetResult();
        var responses = await Task.WhenAll(tasks);

        responses.Count(r => r.StatusCode == HttpStatusCode.NoContent).Should().Be(1,
            "one password reset code can be consumed once, whatever the concurrency");
        responses.Where(r => r.StatusCode != HttpStatusCode.NoContent)
            .Should().OnlyContain(r => r.StatusCode == HttpStatusCode.BadRequest);

        await using (var db = _host.CreateContext())
        {
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "PasswordReset" && a.ActorUserId == userId))
                .Should().Be(1, "the reset is recorded once");
            var token = await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == tokenId);
            token.Status.Should().Be(VerificationTokenStatus.Used);
            var hash = (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId)).PasswordHash!;
            new Pbkdf2PasswordHasher().Verify(hash, "another long password").Should().BeTrue();
        }
    }

    [Fact]
    public async Task Twenty_concurrent_two_factor_recoveries_with_one_recovery_code_mint_exactly_one_session()
    {
        var email = $"tb-recover-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, twoFactor: true, recoveryCode: true, roles: [RoleCodes.Admin]);
        var challenges = await SeedChallengesAsync(userId, Parallel);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = challenges.Select(async challengeId =>
        {
            await gate.Task;
            return await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/recover-2fa",
                new { challengeId, recoveryCode = RecoveryCode });
        }).ToArray();
        gate.SetResult();
        var responses = await Task.WhenAll(tasks);

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1,
            "a recovery code is single use: one conditional UPDATE lets one caller win");
        responses.Where(r => r.StatusCode != HttpStatusCode.OK)
            .Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Unauthorized);

        await using (var db = _host.CreateContext())
        {
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId)).Should().Be(1);
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TwoFactorRecovered" && a.ActorUserId == userId))
                .Should().Be(1);
            (await db.TwoFactorRecoveryCodes.AsNoTracking().Where(c => c.UserId == userId).ToArrayAsync())
                .Should().ContainSingle().Which.ConsumedAt.Should().NotBeNull();
        }
    }
}
