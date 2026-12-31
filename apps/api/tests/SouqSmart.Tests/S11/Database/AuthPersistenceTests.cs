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
using Errors = SouqSmart.Domain.Localization.ErrorCodes;
using SouqSmart.Infrastructure.Security;
using SouqSmart.Tests.S1;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// Read-back for the auth routes (S11 part 5, gap group (a)): register, verify-email, resend-code,
/// login, logout, forgot-password, reset-password, verify-2fa, recover-2fa and google. Every state
/// change is read back with a fresh DbContext; every refused request is checked to leave the rows
/// unchanged. Codes are seeded directly with a known value because the delivery adapter is not
/// configured in S1; the routes under test do all the writing.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class AuthPersistenceTests(S11RealPostgresHost host)
{
    private const string Password = "correct horse battery";
    private const string TotpSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
    private const string RecoveryCode = "ABCDE-FGHIJ";

    private readonly S11RealPostgresHost _host = host;

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode expected, string because)
    {
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, "{0}: {1}", because, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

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

    /// <summary>Seeds one account with a real password hash, optional roles, 2FA and a recovery code.</summary>
    private async Task<Guid> SeedUserAsync(
        string email,
        bool verified = true,
        string[]? roles = null,
        bool twoFactor = false,
        bool recoveryCode = false,
        long? lastUsedStep = null,
        DateTimeOffset? clockNow = null)
    {
        await using var db = _host.CreateContext();
        var now = clockNow ?? DateTimeOffset.UtcNow;
        var hasher = new Pbkdf2PasswordHasher();
        var user = UserAccount.Register(email, hasher.Hash(Password), "Test", "Person", AccountType.Individual, "en", now);

        if (verified)
        {
            user.MarkEmailVerified(now);
        }

        if (twoFactor)
        {
            user.BeginTwoFactorEnrollment(SecretProtector().Protect(TotpSecret), now);
            user.EnableTwoFactor(now);
        }

        if (lastUsedStep is not null)
        {
            user.TryConsumeTwoFactorStep(lastUsedStep.Value, now).Should().BeTrue("the seed records a used step");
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

    private async Task AddSessionAsync(Guid userId, string role = RoleCodes.Customer)
    {
        await using var db = _host.CreateContext();
        var now = DateTimeOffset.UtcNow;
        var token = $"auth-seed-{Guid.NewGuid():N}";
        db.Sessions.Add(Session.Start(userId, new SessionTokenService().HashSessionToken(token), role, now,
            TimeSpan.FromDays(1), null, "tests"));
        await db.SaveChangesAsync();
    }

    private async Task<int> SessionCountAsync(Guid userId)
    {
        await using var db = _host.CreateContext();
        return await db.Sessions.CountAsync(s => s.UserId == userId);
    }

    [Fact]
    public async Task Register_stores_the_account_role_profile_and_token_and_refuses_a_duplicate()
    {
        var email = $"auth-reg-{Guid.NewGuid():N}@example.com";
        var anonymous = _host.Anonymous();

        var created = await S11Http.SendAsync(anonymous, HttpMethod.Post, "/api/v1/auth/register", new
        {
            email,
            password = Password,
            firstName = "Nada",
            lastName = "Hassan",
            displayName = (string?)null,
            phone = (string?)null,
            accountType = "Individual",
            preferredLocale = "en",
        });
        var body = await JsonAsync(created, HttpStatusCode.Created, "register");
        var userId = body.GetProperty("user").GetProperty("id").GetGuid();
        body.GetProperty("links").GetProperty("verifyEmail").GetBoolean().Should().BeTrue();
        body.GetProperty("session").ValueKind.Should().Be(JsonValueKind.Null, "no session exists before verification");
        SessionCookie(created).Should().BeNull("no session cookie is written before verification");

        await using (var db = _host.CreateContext())
        {
            var user = await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId);
            user.Email.Should().Be(email, "the stored address is normalised and the response equals the row");
            user.PasswordHash.Should().NotBeNull().And.StartWith("pbkdf2-sha256$");
            user.PasswordHash!.Should().NotContain(Password, "only the hash is stored");
            new Pbkdf2PasswordHasher().Verify(user.PasswordHash!, Password).Should().BeTrue();
            user.EmailVerifiedAt.Should().BeNull("the account starts unverified");
            user.PreferredLanguage.Should().Be("en");

            var roles = await db.UserRoles.AsNoTracking()
                .Where(r => r.UserId == userId)
                .Join(db.Roles, r => r.RoleId, role => role.Id, (_, role) => role.Code)
                .ToArrayAsync();
            roles.Should().BeEquivalentTo([RoleCodes.Customer], "the account type never grants a role by itself");

            (await db.CustomerProfiles.AsNoTracking().CountAsync(p => p.UserId == userId)).Should().Be(1);

            var token = await db.VerificationTokens.AsNoTracking()
                .SingleAsync(t => t.UserId == userId && t.Purpose == VerificationPurpose.EmailVerification);
            token.Status.Should().Be(VerificationTokenStatus.Pending);
            token.CodeHash.Should().HaveLength(64, "only the hash of the six-digit code is stored");
            token.ConsumedAt.Should().BeNull();
            token.ExpiresAt.Should().BeAfter(DateTimeOffset.UtcNow);

            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "AccountRegistered" && a.ActorUserId == userId))
                .Should().Be(1);
        }

        var duplicate = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/register", new
        {
            email,
            password = Password,
            firstName = "Nada",
            lastName = "Hassan",
            displayName = (string?)null,
            phone = (string?)null,
            accountType = "Individual",
            preferredLocale = "en",
        });
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.CodeOf(duplicate)).Should().Be(Errors.EmailAlreadyRegistered);

        var weak = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/register", new
        {
            email = $"auth-weak-{Guid.NewGuid():N}@example.com",
            password = "short",
            firstName = "Nada",
            lastName = "Hassan",
            displayName = (string?)null,
            phone = (string?)null,
            accountType = "Individual",
            preferredLocale = "en",
        });
        weak.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        await using (var db = _host.CreateContext())
        {
            (await db.UserAccounts.AsNoTracking().CountAsync(u => u.Email == email))
                .Should().Be(1, "a refused registration must not insert a second row");
        }
    }

    [Fact]
    public async Task Verify_email_marks_the_account_consumes_the_token_and_creates_a_session()
    {
        var email = $"auth-verify-{Guid.NewGuid():N}@example.com";
        var anonymous = _host.Anonymous();
        var registered = await S11Http.SendAsync(anonymous, HttpMethod.Post, "/api/v1/auth/register", new
        {
            email,
            password = Password,
            firstName = "Omar",
            lastName = "Said",
            displayName = (string?)null,
            phone = (string?)null,
            accountType = "Individual",
            preferredLocale = "en",
        });
        var userId = (await JsonAsync(registered, HttpStatusCode.Created, "register")).GetProperty("user").GetProperty("id").GetGuid();

        const string code = "424242";
        Guid tokenId;
        await using (var db = _host.CreateContext())
        {
            var token = VerificationToken.Issue(userId, VerificationPurpose.EmailVerification,
                new SessionTokenService().HashVerificationCode(userId, code),
                DateTimeOffset.UtcNow.AddSeconds(5), TimeSpan.FromHours(1));
            db.VerificationTokens.Add(token);
            await db.SaveChangesAsync();
            tokenId = token.Id;
        }

        var wrong = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-email",
            new { email, code = "000000" });
        wrong.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S11Http.CodeOf(wrong)).Should().Be(Errors.CodeInvalidOrExpired);

        await using (var db = _host.CreateContext())
        {
            var token = await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == tokenId);
            token.Status.Should().Be(VerificationTokenStatus.Pending, "one wrong code does not invalidate the token");
            token.AttemptCount.Should().Be(1);
            (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId)).EmailVerifiedAt
                .Should().BeNull("a wrong code must not verify the account");
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId)).Should().Be(0, "a wrong code issues no session");
        }

        var verify = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-email",
            new { email, code });
        await JsonAsync(verify, HttpStatusCode.OK, "verify email");
        SessionCookie(verify).Should().NotBeNull("the verified email is the first point where a session exists");

        await using (var db = _host.CreateContext())
        {
            (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId)).EmailVerifiedAt
                .Should().NotBeNull();

            var token = await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == tokenId);
            token.Status.Should().Be(VerificationTokenStatus.Used, "the code is single use");
            token.ConsumedAt.Should().NotBeNull();
            token.AttemptCount.Should().Be(1);

            var sessions = await db.Sessions.AsNoTracking().Where(s => s.UserId == userId).ToArrayAsync();
            sessions.Should().ContainSingle();
            sessions[0].ActiveRole.Should().Be(RoleCodes.Customer);
            sessions[0].RevokedAt.Should().BeNull();

            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "EmailVerified" && a.ActorUserId == userId))
                .Should().Be(1);
        }
    }

    [Fact]
    public async Task Resend_code_supersedes_the_old_token_and_answers_the_same_for_unknown_or_verified_emails()
    {
        var email = $"auth-resend-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, verified: false);
        Guid oldTokenId;
        await using (var db = _host.CreateContext())
        {
            var token = VerificationToken.Issue(userId, VerificationPurpose.EmailVerification, new string('a', 64),
                DateTimeOffset.UtcNow, TimeSpan.FromHours(1));
            db.VerificationTokens.Add(token);
            await db.SaveChangesAsync();
            oldTokenId = token.Id;
        }

        var resend = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/resend-code", new { email });
        resend.StatusCode.Should().Be(HttpStatusCode.Accepted, await resend.Content.ReadAsStringAsync());

        await using (var db = _host.CreateContext())
        {
            (await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == oldTokenId)).Status
                .Should().Be(VerificationTokenStatus.Superseded, "only the newest code may work");

            var pending = await db.VerificationTokens.AsNoTracking()
                .Where(t => t.UserId == userId && t.Purpose == VerificationPurpose.EmailVerification && t.Status == VerificationTokenStatus.Pending)
                .ToArrayAsync();
            pending.Should().ContainSingle("a fresh code is issued and stored as a hash");
            pending[0].CodeHash.Should().HaveLength(64);

            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "VerificationCodeResent" && a.ActorUserId == userId))
                .Should().Be(1);
        }

        var verifiedEmail = $"auth-resend-ok-{Guid.NewGuid():N}@example.com";
        var verifiedId = await SeedUserAsync(verifiedEmail, verified: true);
        var verifiedResend = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/resend-code",
            new { email = verifiedEmail });
        verifiedResend.StatusCode.Should().Be(HttpStatusCode.Accepted, "the route must not tell which emails exist");

        var unknown = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/resend-code", new
        {
            email = $"auth-resend-none-{Guid.NewGuid():N}@example.com",
        });
        unknown.StatusCode.Should().Be(HttpStatusCode.Accepted);

        await using (var db = _host.CreateContext())
        {
            (await db.VerificationTokens.AsNoTracking().CountAsync(t => t.UserId == verifiedId))
                .Should().Be(0, "an already verified account gets no new code");
        }
    }

    [Fact]
    public async Task Login_stores_the_session_and_a_wrong_password_counts_a_failed_attempt()
    {
        var email = $"auth-login-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email);

        var login = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/login", new
        {
            email,
            password = Password,
            requestedMode = (string?)null,
        });
        var body = await JsonAsync(login, HttpStatusCode.OK, "login");
        var rawToken = SessionCookie(login);
        rawToken.Should().NotBeNull("a signed-in customer receives the session cookie");
        body.GetProperty("session").GetProperty("activeRole").GetString().Should().Be(RoleCodes.Customer);

        await using (var db = _host.CreateContext())
        {
            var hash = new SessionTokenService().HashSessionToken(rawToken!);
            var session = await db.Sessions.AsNoTracking().SingleAsync(s => s.TokenHash == hash);
            session.UserId.Should().Be(userId);
            session.ActiveRole.Should().Be(RoleCodes.Customer);
            session.ActiveCompanyId.Should().BeNull();
            session.RevokedAt.Should().BeNull();
            session.ExpiresAt.Should().BeAfter(DateTimeOffset.UtcNow);

            var user = await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId);
            user.LastLoginAt.Should().NotBeNull();
            user.FailedLoginCount.Should().Be(0);

            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "LoggedIn" && a.ActorUserId == userId))
                .Should().Be(1);
        }

        var wrong = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/login", new
        {
            email,
            password = "wrong password",
            requestedMode = (string?)null,
        });
        wrong.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await S11Http.CodeOf(wrong)).Should().Be(Errors.InvalidCredentials);

        await using (var db = _host.CreateContext())
        {
            var user = await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId);
            user.FailedLoginCount.Should().Be(1, "the failed attempt is stored on the account row");
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId))
                .Should().Be(1, "a wrong password issues no session");
        }

        var vendorMode = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/login", new
        {
            email,
            password = Password,
            requestedMode = "Vendor",
        });
        vendorMode.StatusCode.Should().Be(HttpStatusCode.Forbidden, "vendor mode needs a company context");
        (await S11Http.CodeOf(vendorMode)).Should().Be(Errors.RoleSwitchNotPermitted);
        (await SessionCountAsync(userId)).Should().Be(1);
    }

    [Fact]
    public async Task Logout_revokes_the_caller_session_or_every_session_with_all_devices()
    {
        var single = await _host.ActorAsync([RoleCodes.Customer]);
        await AddSessionAsync(single.UserId);
        (await SessionCountAsync(single.UserId)).Should().Be(2);

        var logout = await S11Http.SendAsync(single.Client, HttpMethod.Post, "/api/v1/auth/logout", new { allDevices = false });
        logout.StatusCode.Should().Be(HttpStatusCode.NoContent, await logout.Content.ReadAsStringAsync());

        await using (var db = _host.CreateContext())
        {
            var hash = new SessionTokenService().HashSessionToken(single.RawToken);
            var caller = await db.Sessions.AsNoTracking().SingleAsync(s => s.TokenHash == hash);
            caller.RevokedAt.Should().NotBeNull("the session row is the evidence, not the cleared cookie");
            caller.RevokedReason.Should().Be(Session.RevokedByLogout);

            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == single.UserId && s.RevokedAt == null))
                .Should().Be(1, "a single-device logout leaves the other session active");

            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "LoggedOut" && a.ActorUserId == single.UserId))
                .Should().Be(1);
        }

        (await single.Client.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var all = await _host.ActorAsync([RoleCodes.Customer]);
        await AddSessionAsync(all.UserId);
        var logoutAll = await S11Http.SendAsync(all.Client, HttpMethod.Post, "/api/v1/auth/logout", new { allDevices = true });
        logoutAll.StatusCode.Should().Be(HttpStatusCode.NoContent, await logoutAll.Content.ReadAsStringAsync());

        await using (var db = _host.CreateContext())
        {
            var sessions = await db.Sessions.AsNoTracking().Where(s => s.UserId == all.UserId).ToArrayAsync();
            sessions.Should().HaveCount(2);
            sessions.Should().OnlyContain(s => s.RevokedAt != null && s.RevokedReason == Session.RevokedByUser,
                "all devices are revoked in the same write");

            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "LoggedOutAllDevices" && a.ActorUserId == all.UserId))
                .Should().Be(1);
        }

        (await all.Client.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var anonymous = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/logout", new { allDevices = true });
        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "logout needs a session");
    }

    [Fact]
    public async Task Forgot_and_reset_password_replace_the_hash_and_revoke_all_sessions()
    {
        var email = $"auth-reset-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email);
        await AddSessionAsync(userId);
        await AddSessionAsync(userId);

        var forgot = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/forgot-password", new { email });
        forgot.StatusCode.Should().Be(HttpStatusCode.Accepted, await forgot.Content.ReadAsStringAsync());

        await using (var db = _host.CreateContext())
        {
            var token = await db.VerificationTokens.AsNoTracking()
                .SingleAsync(t => t.UserId == userId && t.Purpose == VerificationPurpose.PasswordReset);
            token.Status.Should().Be(VerificationTokenStatus.Pending);
            token.CodeHash.Should().HaveLength(64, "the reset code is stored as a hash");
            token.ExpiresAt.Should().BeAfter(DateTimeOffset.UtcNow);

            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "PasswordResetRequested" && a.ActorUserId == userId))
                .Should().Be(1);
        }

        const string code = "313131";
        Guid tokenId;
        await using (var db = _host.CreateContext())
        {
            var token = VerificationToken.Issue(userId, VerificationPurpose.PasswordReset,
                new SessionTokenService().HashVerificationCode(userId, code),
                DateTimeOffset.UtcNow.AddSeconds(5), TimeSpan.FromMinutes(30));
            db.VerificationTokens.Add(token);
            await db.SaveChangesAsync();
            tokenId = token.Id;
        }

        var wrong = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/reset-password",
            new { email, code = "999999", newPassword = "another long password" });
        wrong.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S11Http.CodeOf(wrong)).Should().Be(Errors.CodeInvalidOrExpired);

        await using (var db = _host.CreateContext())
        {
            var user = await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId);
            new Pbkdf2PasswordHasher().Verify(user.PasswordHash!, Password)
                .Should().BeTrue("a refused reset must not change the password");
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId && s.RevokedAt == null))
                .Should().Be(2, "a refused reset must not revoke the sessions");
        }

        var reset = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/reset-password",
            new { email, code, newPassword = "another long password" });
        reset.StatusCode.Should().Be(HttpStatusCode.NoContent, await reset.Content.ReadAsStringAsync());

        await using (var db = _host.CreateContext())
        {
            var user = await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId);
            new Pbkdf2PasswordHasher().Verify(user.PasswordHash!, "another long password").Should().BeTrue();
            new Pbkdf2PasswordHasher().Verify(user.PasswordHash!, Password).Should().BeFalse("the old password no longer works");

            var token = await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == tokenId);
            token.Status.Should().Be(VerificationTokenStatus.Used);
            token.ConsumedAt.Should().NotBeNull();

            var sessions = await db.Sessions.AsNoTracking().Where(s => s.UserId == userId).ToArrayAsync();
            sessions.Should().HaveCount(2);
            sessions.Should().OnlyContain(s => s.RevokedAt != null && s.RevokedReason == Session.RevokedByPasswordReset,
                "a password reset ends every session");

            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "PasswordReset" && a.ActorUserId == userId))
                .Should().Be(1);
        }

        var newLogin = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/login",
            new { email, password = "another long password", requestedMode = (string?)null });
        newLogin.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Two_factor_login_accepts_one_totp_code_once_and_rejects_a_replay()
    {
        var email = $"auth-2fa-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, roles: [RoleCodes.Admin], twoFactor: true);

        var login = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/login",
            new { email, password = Password, requestedMode = (string?)null });
        var challenge = await JsonAsync(login, HttpStatusCode.OK, "privileged login");
        challenge.GetProperty("links").GetProperty("twoFactorRequired").GetBoolean().Should().BeTrue();
        challenge.GetProperty("session").ValueKind.Should().Be(JsonValueKind.Null);
        SessionCookie(login).Should().BeNull("INV-05: no privileged session before the second factor");
        var challengeId = challenge.GetProperty("links").GetProperty("challengeId").GetGuid();

        var code = S1TestHost.TotpCode(TotpSecret, DateTimeOffset.UtcNow);
        var verify = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
            new { challengeId, code });
        await JsonAsync(verify, HttpStatusCode.OK, "verify 2fa");
        var rawToken = SessionCookie(verify);
        rawToken.Should().NotBeNull();

        await using (var db = _host.CreateContext())
        {
            var session = await db.Sessions.AsNoTracking()
                .SingleAsync(s => s.TokenHash == new SessionTokenService().HashSessionToken(rawToken!));
            session.UserId.Should().Be(userId);
            session.ActiveRole.Should().Be(RoleCodes.Admin, "the privileged role is stored on the new session");
            session.RevokedAt.Should().BeNull();

            (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId)).TwoFactorLastUsedStep
                .Should().NotBeNull("the used time step is stored so the code cannot be replayed");

            (await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == challengeId)).Status
                .Should().Be(VerificationTokenStatus.Used, "the challenge is single use");

            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TwoFactorVerified" && a.ActorUserId == userId))
                .Should().Be(1);
        }

        var replayLogin = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/login",
            new { email, password = Password, requestedMode = (string?)null });
        var replayChallenge = (await JsonAsync(replayLogin, HttpStatusCode.OK, "second login"))
            .GetProperty("links").GetProperty("challengeId").GetGuid();

        var replay = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
            new { challengeId = replayChallenge, code });
        replay.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await S11Http.CodeOf(replay)).Should().Be(Errors.TwoFactorInvalid);

        await using (var db = _host.CreateContext())
        {
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId))
                .Should().Be(1, "a replay of the same time step mints no second session");
            (await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == replayChallenge)).AttemptCount
                .Should().Be(0, "a replay of a valid code is refused but not counted as a failed attempt");
        }

        var unknown = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
            new { challengeId = Guid.NewGuid(), code });
        unknown.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S11Http.CodeOf(unknown)).Should().Be(Errors.CodeInvalidOrExpired);
    }

    [Fact]
    public async Task Two_factor_code_used_in_its_step_stays_refused_after_the_step_boundary()
    {
        // Found by the part 5 soak: the replay guard compared the CLOCK step, so a code used
        // just before a 30-second boundary was inside the ±1 TOTP window after it and was
        // accepted again. The guard must consume the step of the matched code.
        var email = $"auth-2fa-window-{Guid.NewGuid():N}@example.com";

        // Freeze the server clock at a fixed TOTP step: the test must not depend on how much of
        // the real 30-second step is left while the user is seeded and logged in.
        var fixedNow = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var currentStep = fixedNow.ToUnixTimeSeconds() / 30;
        var previousStep = currentStep - 1;
        var userId = await SeedUserAsync(email, roles: [RoleCodes.Admin], twoFactor: true,
            lastUsedStep: previousStep, clockNow: fixedNow);

        _host.Clock.Freeze(fixedNow);
        try
        {
            var login = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/login",
                new { email, password = Password, requestedMode = (string?)null });
            var challengeId = (await JsonAsync(login, HttpStatusCode.OK, "privileged login"))
                .GetProperty("links").GetProperty("challengeId").GetGuid();

            // The previous step's code is still inside the ±1 window, but its step was already used.
            var previousCode = S1TestHost.TotpCode(TotpSecret, fixedNow.AddSeconds(-25));
            var replay = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
                new { challengeId, code = previousCode });
            replay.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await S11Http.CodeOf(replay)).Should().Be(Errors.TwoFactorInvalid);

            await using (var db = _host.CreateContext())
            {
                (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId))
                    .Should().Be(0, "a used code mints no session");
                (await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == challengeId)).AttemptCount
                    .Should().Be(0, "a replay of a valid code is refused but not counted as a failed attempt");
                (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId)).TwoFactorLastUsedStep
                    .Should().Be(previousStep, "the refused step does not move the stored step");
                (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TwoFactorVerified" && a.ActorUserId == userId))
                    .Should().Be(0);
            }

            // The current step's code is a fresh step and still signs in.
            var fresh = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/verify-2fa",
                new { challengeId, code = S1TestHost.TotpCode(TotpSecret, fixedNow) });
            await JsonAsync(fresh, HttpStatusCode.OK, "a fresh step signs in");
            SessionCookie(fresh).Should().NotBeNull();

            await using (var db = _host.CreateContext())
            {
                (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId)).Should().Be(1);
                (await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == userId)).TwoFactorLastUsedStep
                    .Should().Be(currentStep);
            }
        }
        finally
        {
            _host.Clock.Unfreeze();
        }
    }

    [Fact]
    public async Task Recovery_code_consumes_once_revokes_old_sessions_and_rejects_reuse()
    {
        var email = $"auth-recover-{Guid.NewGuid():N}@example.com";
        var userId = await SeedUserAsync(email, roles: [RoleCodes.Admin], twoFactor: true, recoveryCode: true);
        await AddSessionAsync(userId, RoleCodes.Admin);

        var login = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/login",
            new { email, password = Password, requestedMode = (string?)null });
        var challengeId = (await JsonAsync(login, HttpStatusCode.OK, "privileged login"))
            .GetProperty("links").GetProperty("challengeId").GetGuid();

        var recover = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/recover-2fa",
            new { challengeId, recoveryCode = RecoveryCode.ToLowerInvariant().Replace('-', ' ') });
        await JsonAsync(recover, HttpStatusCode.OK, "recover 2fa");
        var rawToken = SessionCookie(recover);
        rawToken.Should().NotBeNull();

        await using (var db = _host.CreateContext())
        {
            var codes = await db.TwoFactorRecoveryCodes.AsNoTracking().Where(c => c.UserId == userId).ToArrayAsync();
            codes.Should().ContainSingle();
            codes[0].ConsumedAt.Should().NotBeNull("a recovery code works once");

            var sessions = await db.Sessions.AsNoTracking().Where(s => s.UserId == userId).ToArrayAsync();
            sessions.Should().HaveCount(2);
            sessions.Should().Contain(s => s.TokenHash == new SessionTokenService().HashSessionToken(rawToken!)
                && s.RevokedAt == null && s.ActiveRole == RoleCodes.Admin);
            sessions.Where(s => s.TokenHash != new SessionTokenService().HashSessionToken(rawToken!))
                .Should().OnlyContain(s => s.RevokedAt != null && s.RevokedReason == Session.RevokedByTwoFactorRecovery,
                    "a recovered account ends every session that already existed");

            (await db.VerificationTokens.AsNoTracking().SingleAsync(t => t.Id == challengeId)).Status
                .Should().Be(VerificationTokenStatus.Used);

            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "TwoFactorRecovered" && a.ActorUserId == userId))
                .Should().Be(1);
        }

        var secondLogin = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/login",
            new { email, password = Password, requestedMode = (string?)null });
        var secondChallenge = (await JsonAsync(secondLogin, HttpStatusCode.OK, "second login"))
            .GetProperty("links").GetProperty("challengeId").GetGuid();

        var reuse = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/recover-2fa",
            new { challengeId = secondChallenge, recoveryCode = RecoveryCode });
        reuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await S11Http.CodeOf(reuse)).Should().Be(Errors.TwoFactorInvalid);

        await using (var db = _host.CreateContext())
        {
            (await db.Sessions.AsNoTracking().CountAsync(s => s.UserId == userId))
                .Should().Be(2, "a reused recovery code mints no new session");
        }
    }

    [Fact]
    public async Task Google_sign_in_answers_not_configured_and_writes_nothing()
    {
        int users;
        int sessions;
        int audits;
        await using (var db = _host.CreateContext())
        {
            users = await db.UserAccounts.CountAsync();
            sessions = await db.Sessions.CountAsync();
            audits = await db.AuditLogs.CountAsync();
        }

        var response = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/google",
            new { idToken = "google-id-token" });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S11Http.CodeOf(response)).Should().Be(Errors.OAuthNotConfigured);
        SessionCookie(response).Should().BeNull();

        var empty = await S11Http.SendAsync(_host.Anonymous(), HttpMethod.Post, "/api/v1/auth/google",
            new { idToken = string.Empty });
        empty.StatusCode.Should().Be(HttpStatusCode.BadRequest, "an empty token is a validation error");

        await using (var db = _host.CreateContext())
        {
            (await db.UserAccounts.CountAsync()).Should().Be(users, "the route writes no account");
            (await db.Sessions.CountAsync()).Should().Be(sessions, "the route writes no session");
            (await db.AuditLogs.CountAsync()).Should().Be(audits, "the route writes no audit row");
        }
    }

}
