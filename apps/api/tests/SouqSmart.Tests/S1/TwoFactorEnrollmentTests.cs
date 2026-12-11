using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Tests.S1;

/// <summary>
/// The bootstrap path for a privileged account: sign in (setup-only session), enrol a second
/// factor, and then be forced through the challenge on every later sign-in. INV-05 stays
/// intact because a setup-only session holds no role and no permission.
/// </summary>
public sealed class TwoFactorEnrollmentTests : IClassFixture<S1TestHost>
{
    private const string Password = "correct horse battery";

    private readonly S1TestHost _host;

    public TwoFactorEnrollmentTests(S1TestHost host) => _host = host;

    [Fact]
    public async Task Privileged_account_without_two_factor_gets_a_setup_only_session()
    {
        var email = await RegisterVerifyAndPromoteAsync("setup.only@example.com");
        var client = _host.CreateBrowser();

        var login = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/login", new { email, password = Password });

        login.StatusCode.Should().Be(HttpStatusCode.OK);
        login.Headers.Contains("Set-Cookie").Should().BeTrue("the setup session must exist");

        var me = await client.GetAsync("/api/v1/auth/me");
        var identity = await me.Content.ReadFromJsonAsync<IdentityBody>();

        identity!.Permissions.Should().BeEmpty("a setup-only session carries no capability");
        identity.Roles.Should().BeEmpty();
        identity.ActiveRole.Should().Be("TwoFactorSetup");

        // Nothing else is reachable with that session.
        var profile = await client.GetAsync("/api/v1/account/profile");
        profile.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var unauthorised = await S1TestHost.PostAsJsonAsync(client, "/api/v1/account/switch-role",
            new { role = "Customer" }, ReadCookie(login, "ss_csrf"));
        unauthorised.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Enrollment_enables_two_factor_and_forces_the_challenge_next_time()
    {
        var email = await RegisterVerifyAndPromoteAsync("enrol@example.com");
        var client = _host.CreateBrowser();

        var login = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/login", new { email, password = Password });
        var csrf = ReadCookie(login, "ss_csrf")!;

        var setup = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/2fa/setup", new { }, csrf);
        setup.StatusCode.Should().Be(HttpStatusCode.OK);

        var material = await setup.Content.ReadFromJsonAsync<SetupBody>();
        material!.Secret.Should().NotBeNullOrWhiteSpace();
        material.OtpAuthUri.Should().StartWith("otpauth://totp/");

        var pending = _host.Identity.Users.Single(u => u.Email == email);
        pending.TwoFactorEnabled.Should().BeFalse("enrolment is not complete before the first code");

        var code = S1TestHost.TotpCode(material.Secret, _host.Clock.UtcNow);

        var enable = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/2fa/enable", new { code }, csrf);

        enable.StatusCode.Should().Be(HttpStatusCode.OK);
        enable.Headers.CacheControl!.NoStore.Should().BeTrue("the codes must not be cached");
        pending.TwoFactorEnabled.Should().BeTrue();

        // The plaintext codes exist only in this response.
        var issued = await enable.Content.ReadFromJsonAsync<CodesBody>();
        issued!.RecoveryCodes.Should().HaveCount(RecoveryCodeGenerator.CodeCount);

        var stored = _host.Identity.RecoveryCodes.Where(code => code.UserId == pending.Id).ToArray();
        stored.Should().HaveCount(RecoveryCodeGenerator.CodeCount);
        stored.Should().OnlyContain(code => !issued.RecoveryCodes.Contains(code.CodeHash));
        stored.Select(code => code.CodeHash).Should().BeEquivalentTo(
            issued.RecoveryCodes.Select(code => RecoveryCodeGenerator.Hash(pending.Id, code)));

        // The setup session is revoked; the next sign-in must answer with a challenge.
        (await client.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var second = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/login",
            new { email, password = Password });

        var body = await second.Content.ReadFromJsonAsync<AuthBody>();
        body!.Links.TwoFactorRequired.Should().BeTrue();
        second.Headers.Contains("Set-Cookie").Should().BeFalse();
    }

    [Fact]
    public async Task Enrollment_rejects_a_wrong_code_and_a_second_setup()
    {
        var email = await RegisterVerifyAndPromoteAsync("bad.code@example.com");
        var client = _host.CreateBrowser();

        var login = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/login", new { email, password = Password });
        var csrf = ReadCookie(login, "ss_csrf")!;

        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/2fa/setup", new { }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var wrong = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/2fa/enable", new { code = "000000" }, csrf);
        wrong.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await wrong.Content.ReadFromJsonAsync<ErrorResponse>())!.Code.Should().Be(ErrorCodes.TwoFactorInvalid);

        var pending = _host.Identity.Users.Single(u => u.Email == email);
        pending.TwoFactorEnabled.Should().BeFalse();

        // A second setup call replaces nothing: it is refused while not yet enabled? No —
        // it restarts enrolment, so the first secret is superseded. That is allowed once.
        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/2fa/setup", new { }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
        var protector = new Infrastructure.Security.AesGcmSecretProtector(new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:SecretEncryptionKey"] = Convert.ToBase64String(new byte[32]),
            })
            .Build());

        pending.BeginTwoFactorEnrollment(protector.Protect(secret), _host.Clock.UtcNow);
        pending.EnableTwoFactor(_host.Clock.UtcNow);

        var again = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/2fa/setup", new { }, csrf);
        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await again.Content.ReadFromJsonAsync<ErrorResponse>())!.Code.Should().Be(ErrorCodes.TwoFactorAlreadyEnabled);
    }

    [Fact]
    public async Task A_totp_code_cannot_be_replayed_in_the_same_step()
    {
        var email = await RegisterVerifyAndPromoteAsync("replay.totp@example.com");
        var secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
        var protector = new Infrastructure.Security.AesGcmSecretProtector(new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:SecretEncryptionKey"] = Convert.ToBase64String(new byte[32]),
            })
            .Build());

        var user = _host.Identity.Users.Single(u => u.Email == email);
        user.BeginTwoFactorEnrollment(protector.Protect(secret), _host.Clock.UtcNow);
        user.EnableTwoFactor(_host.Clock.UtcNow);

        var code = S1TestHost.TotpCode(secret, _host.Clock.UtcNow);

        var firstChallenge = await ChallengeAsync(email);
        var first = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/verify-2fa",
            new { challengeId = firstChallenge, code });
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        // The same code, still inside its 30-second step, must not mint a second session.
        var secondChallenge = await ChallengeAsync(email);
        var second = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/verify-2fa",
            new { challengeId = secondChallenge, code });

        second.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private async Task<Guid> ChallengeAsync(string email)
    {
        var login = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/login",
            new { email, password = Password });

        var body = await login.Content.ReadFromJsonAsync<AuthBody>();
        body!.Links.TwoFactorRequired.Should().BeTrue();

        return body.Links.ChallengeId!.Value;
    }

    private async Task<string> RegisterVerifyAndPromoteAsync(string email)
    {
        var client = _host.CreateBrowser();

        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/register", new
        {
            email,
            password = Password,
            displayName = "Privileged Person",
            accountType = "Individual",
            preferredLocale = "en",
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        var code = _host.Codes.CodeFor(email, VerificationPurpose.EmailVerification);
        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/verify-email", new { email, code }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var user = _host.Identity.Users.Single(u => u.Email == email);
        _host.Identity.ReplaceRoles(user.Id, RoleCodes.Admin);

        return email;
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
