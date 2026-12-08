using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Tests.S1;

/// <summary>
/// Recovery codes: shown once, hashed at rest, single use, and a sign-in path that revokes
/// every other session. The password step is still required, so the codes alone are useless.
/// </summary>
public sealed class RecoveryCodeTests : IClassFixture<S1TestHost>
{
    private const string Password = "correct horse battery";

    private readonly S1TestHost _host;

    public RecoveryCodeTests(S1TestHost host) => _host = host;

    [Fact]
    public async Task A_recovery_code_signs_in_once_and_the_rest_stay_valid()
    {
        var (email, codes) = await EnrolAsync("recover.once@example.com");
        var user = _host.Identity.Users.Single(candidate => candidate.Email == email);

        var challenge = await ChallengeAsync(email);
        var client = _host.CreateBrowser();

        // Separators and case are ignored, so a user may type the code as printed or not.
        var typed = codes[0].Replace("-", " ").ToLowerInvariant();

        var recovery = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/recover-2fa",
            new { challengeId = challenge, recoveryCode = typed });

        recovery.StatusCode.Should().Be(HttpStatusCode.OK);
        recovery.Headers.Contains("Set-Cookie").Should().BeTrue();

        var identity = await (await client.GetAsync("/api/v1/auth/me")).Content.ReadFromJsonAsync<IdentityBody>();
        identity!.ActiveRole.Should().Be(RoleCodes.Admin);
        identity.Permissions.Should().NotBeEmpty();

        // The used code is dead.
        var secondChallenge = await ChallengeAsync(email);
        var reused = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/recover-2fa",
            new { challengeId = secondChallenge, recoveryCode = codes[0] });

        reused.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await reused.Content.ReadFromJsonAsync<ErrorResponse>())!.Code.Should().Be(ErrorCodes.TwoFactorInvalid);

        // A different code from the same set still works: only the used one is consumed.
        var thirdChallenge = await ChallengeAsync(email);
        var next = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/recover-2fa",
            new { challengeId = thirdChallenge, recoveryCode = codes[1] });

        next.StatusCode.Should().Be(HttpStatusCode.OK);

        (await _host.Identity.CountUnusedRecoveryCodesAsync(user.Id, default))
            .Should().Be(RecoveryCodeGenerator.CodeCount - 2);
    }

    [Fact]
    public async Task An_unknown_recovery_code_is_refused_without_a_session()
    {
        var (email, _) = await EnrolAsync("recover.unknown@example.com");

        var challenge = await ChallengeAsync(email);
        var response = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/recover-2fa",
            new { challengeId = challenge, recoveryCode = "ZZZZZ-ZZZZZ" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Set-Cookie").Should().BeFalse();
        (await response.Content.ReadFromJsonAsync<ErrorResponse>())!.Code.Should().Be(ErrorCodes.TwoFactorInvalid);
    }

    [Fact]
    public async Task Recovery_ends_every_other_session()
    {
        var (email, codes) = await EnrolAsync("recover.sessions@example.com");
        var secretUser = _host.Identity.Users.Single(candidate => candidate.Email == email);

        // A normal TOTP sign-in first, so an established session exists before recovery. The
        // clock moves a full step because enrolment already used the current one.
        _host.Clock.Advance(TimeSpan.FromSeconds(30));

        var totpChallenge = await ChallengeAsync(email);
        var established = _host.CreateBrowser();
        var totp = await S1TestHost.PostAsJsonAsync(established, "/api/v1/auth/verify-2fa",
            new { challengeId = totpChallenge, code = Totp(_host, secretUser) });

        totp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await established.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);

        var challenge = await ChallengeAsync(email);
        var recovery = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/recover-2fa",
            new { challengeId = challenge, recoveryCode = codes[0] });

        recovery.StatusCode.Should().Be(HttpStatusCode.OK);

        // The session that existed before the recovery is gone.
        (await established.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        _host.Identity.Sessions
            .Where(session => session.UserId == secretUser.Id && session.IsActive(_host.Clock.UtcNow))
            .Should().ContainSingle("only the session issued by the recovery is active");
    }

    [Fact]
    public async Task Concurrent_attempts_with_one_code_let_exactly_one_through()
    {
        var (email, codes) = await EnrolAsync("recover.race@example.com");

        var challenge = await ChallengeAsync(email);

        // The same challenge and the same code, at the same time.
        var responses = await Task.WhenAll(
            S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/recover-2fa",
                new { challengeId = challenge, recoveryCode = codes[0] }),
            S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/recover-2fa",
                new { challengeId = challenge, recoveryCode = codes[0] }));

        var statuses = responses.Select(response => response.StatusCode).ToArray();

        statuses.Count(status => status == HttpStatusCode.OK).Should().Be(1, "only one caller may consume the code");

        var loser = responses.Single(response => response.StatusCode != HttpStatusCode.OK);

        loser.StatusCode.Should().BeOneOf(
            [HttpStatusCode.Unauthorized, HttpStatusCode.BadRequest],
            "the losing caller is refused like a wrong or an expired code");
        loser.Headers.Contains("Set-Cookie").Should().BeFalse();

        var user = _host.Identity.Users.Single(candidate => candidate.Email == email);

        _host.Identity.Sessions
            .Count(session => session.UserId == user.Id && session.IsActive(_host.Clock.UtcNow))
            .Should().Be(1, "a second concurrent call must not mint a second session");
    }

    [Fact]
    public async Task The_audit_log_records_the_recovery_without_the_code()
    {
        var (email, codes) = await EnrolAsync("recover.audit@example.com");

        var challenge = await ChallengeAsync(email);
        var recovery = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/recover-2fa",
            new { challengeId = challenge, recoveryCode = codes[0] });

        recovery.StatusCode.Should().Be(HttpStatusCode.OK);

        var user = _host.Identity.Users.Single(candidate => candidate.Email == email);
        var entry = _host.Identity.AuditEntries.Single(record =>
            record.Action == "TwoFactorRecovered" && record.ActorUserId == user.Id);

        entry.Data.Should().Contain("remainingCodes");
        entry.Data.Should().NotContain(RecoveryCodeGenerator.Normalize(codes[0]));
    }

    [Fact]
    public async Task A_recovery_attempt_without_a_challenge_is_refused()
    {
        var (_, codes) = await EnrolAsync("recover.nochallenge@example.com");

        var response = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/recover-2fa",
            new { challengeId = Guid.NewGuid(), recoveryCode = codes[0] });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Headers.Contains("Set-Cookie").Should().BeFalse();
    }

    private static string Totp(S1TestHost host, Domain.Entities.UserAccount user)
    {
        var protector = new Infrastructure.Security.AesGcmSecretProtector(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:SecretEncryptionKey"] = Convert.ToBase64String(new byte[32]),
            })
            .Build());

        return S1TestHost.TotpCode(protector.Unprotect(user.TwoFactorSecretEncrypted!), host.Clock.UtcNow);
    }

    private async Task<Guid> ChallengeAsync(string email)
    {
        var login = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/login",
            new { email, password = Password });

        var body = await login.Content.ReadFromJsonAsync<AuthBody>();
        body!.Links.TwoFactorRequired.Should().BeTrue();

        return body.Links.ChallengeId!.Value;
    }

    /// <summary>Register, verify, promote to Admin, then enrol 2FA and capture the codes.</summary>
    private async Task<(string Email, string[] Codes)> EnrolAsync(string email)
    {
        var client = _host.CreateBrowser();

        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/register", new
        {
            email,
            password = Password,
            displayName = "Recovery Person",
            accountType = "Individual",
            preferredLocale = "en",
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        var verificationCode = _host.Codes.CodeFor(email, VerificationPurpose.EmailVerification);
        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/verify-email", new { email, code = verificationCode }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var user = _host.Identity.Users.Single(candidate => candidate.Email == email);
        _host.Identity.ReplaceRoles(user.Id, RoleCodes.Admin);

        var setupClient = _host.CreateBrowser();
        var setupLogin = await S1TestHost.PostAsJsonAsync(setupClient, "/api/v1/auth/login",
            new { email, password = Password });
        var csrf = ReadCookie(setupLogin, "ss_csrf")!;

        var setup = await S1TestHost.PostAsJsonAsync(setupClient, "/api/v1/auth/2fa/setup", new { }, csrf);
        setup.StatusCode.Should().Be(HttpStatusCode.OK);

        var material = await setup.Content.ReadFromJsonAsync<SetupBody>();
        var code = S1TestHost.TotpCode(material!.Secret, _host.Clock.UtcNow);

        var enable = await S1TestHost.PostAsJsonAsync(setupClient, "/api/v1/auth/2fa/enable", new { code }, csrf);
        enable.StatusCode.Should().Be(HttpStatusCode.OK);

        var issued = await enable.Content.ReadFromJsonAsync<CodesBody>();

        return (email, issued!.RecoveryCodes);
    }

    private static string? ReadCookie(HttpResponseMessage response, string name)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return null;
        }

        foreach (var value in values)
        {
            var part = value.Split(';')[0];
            var index = part.IndexOf('=');

            if (index > 0 && part[..index] == name)
            {
                return part[(index + 1)..];
            }
        }

        return null;
    }

    private sealed record SetupBody(string Secret, string OtpAuthUri);

    private sealed record CodesBody(string[] RecoveryCodes);

    private sealed record AuthBody(IdentityBody User, LinksBody Links);

    private sealed record LinksBody(bool? TwoFactorRequired, Guid? ChallengeId);

    private sealed record IdentityBody(string ActiveRole, string[] Roles, string[] Permissions);
}
