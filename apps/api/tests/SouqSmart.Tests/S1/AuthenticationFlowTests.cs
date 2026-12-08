using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Tests.S1;

/// <summary>
/// The S1 authentication paths, through the real pipeline: routing, CSRF, the session
/// handler, the MediatR pipeline and the error envelope.
/// </summary>
public sealed class AuthenticationFlowTests : IClassFixture<S1TestHost>
{
    private const string Password = "correct horse battery";

    private readonly S1TestHost _host;

    public AuthenticationFlowTests(S1TestHost host) => _host = host;

    [Fact]
    public async Task Register_returns_201_without_a_session_cookie()
    {
        var client = _host.CreateBrowser();

        var response = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/register", new
        {
            email = "new.user@example.com",
            password = Password,
            displayName = "New User",
            accountType = "Individual",
            preferredLocale = "en",
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Contains("Set-Cookie").Should().BeFalse("no session exists before verification");

        var body = await response.Content.ReadFromJsonAsync<AuthBody>();
        body!.User.Email.Should().Be("new.user@example.com");
        body.User.EmailVerified.Should().BeFalse();
        body.Links.VerifyEmail.Should().BeTrue();
        body.Session.Should().BeNull();
    }

    [Fact]
    public async Task Register_stores_a_hash_and_never_the_password()
    {
        var email = "hash.check@example.com";
        var client = _host.CreateBrowser();

        await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/register", new
        {
            email,
            password = Password,
            firstName = "Hash",
            lastName = "Check",
            accountType = "Individual",
            preferredLocale = "ar",
        });

        var user = _host.Identity.Users.Single(u => u.Email == email);
        user.PasswordHash.Should().NotBeNull().And.NotContain(Password);
        user.PasswordHash!.Should().StartWith("pbkdf2-sha256$");
    }

    [Fact]
    public async Task Register_with_a_duplicate_email_returns_409()
    {
        var email = "duplicate@example.com";
        var client = _host.CreateBrowser();
        var payload = new
        {
            email,
            password = Password,
            displayName = "Duplicate",
            accountType = "Individual",
            preferredLocale = "en",
        };

        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/register", payload))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        var second = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/register", payload);

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Error(second)).Code.Should().Be(ErrorCodes.EmailAlreadyRegistered);
    }

    [Fact]
    public async Task Register_with_a_short_password_returns_the_validation_envelope()
    {
        var client = _host.CreateBrowser();

        var response = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/register", new
        {
            email = "short@example.com",
            password = "short",
            displayName = "Short",
            accountType = "Individual",
            preferredLocale = "en",
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var body = await response.Content.ReadFromJsonAsync<ValidationErrorResponse>();
        body!.Code.Should().Be(ErrorCodes.ValidationError);
        body.Errors.Should().Contain(field => field.Field == "Password");
    }

    [Fact]
    public async Task Login_before_verification_is_refused_with_EMAIL_NOT_VERIFIED()
    {
        var email = await RegisterAsync("unverified@example.com");

        var response = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/login", new
        {
            email,
            password = Password,
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Error(response)).Code.Should().Be(ErrorCodes.EmailNotVerified);
    }

    [Fact]
    public async Task Verify_email_issues_a_session_and_me_returns_the_caller()
    {
        var email = await RegisterAsync("verified@example.com");
        var code = _host.Codes.CodeFor(email, VerificationPurpose.EmailVerification);
        code.Should().NotBeNull();

        var client = _host.CreateBrowser();
        var verify = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/verify-email", new { email, code });

        verify.StatusCode.Should().Be(HttpStatusCode.OK);
        var csrf = ReadCookie(verify, "ss_csrf");
        csrf.Should().NotBeNull();

        var me = await client.GetAsync("/api/v1/auth/me");

        me.StatusCode.Should().Be(HttpStatusCode.OK);
        var identity = await me.Content.ReadFromJsonAsync<IdentityBody>();
        identity!.Email.Should().Be(email);
        identity.Permissions.Should().Contain("profile.read");
        identity.Permissions.Should().NotContain("admin.companies.review");
    }

    [Fact]
    public async Task Verify_email_rejects_a_replayed_code()
    {
        var email = await RegisterAsync("replay@example.com");
        var code = _host.Codes.CodeFor(email, VerificationPurpose.EmailVerification)!;
        var client = _host.CreateBrowser();

        var accepted = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/verify-email", new { email, code });
        accepted.StatusCode.Should().Be(HttpStatusCode.OK);

        // The client now holds a session cookie, so the replay must carry the CSRF token.
        var replay = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/verify-email",
            new { email, code }, ReadCookie(accepted, "ss_csrf"));

        replay.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Error(replay)).Code.Should().Be(ErrorCodes.CodeInvalidOrExpired);
    }

    [Fact]
    public async Task Login_wrong_password_and_unknown_email_answer_identically()
    {
        var email = await RegisterAsync("enumeration@example.com");
        await VerifyAsync(email);
        var client = _host.CreateBrowser();

        var wrongPassword = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/login", new { email, password = "wrong password" });
        var unknownEmail = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/login", new
        {
            email = "nobody@example.com",
            password = Password,
        });

        wrongPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        unknownEmail.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var first = await Error(wrongPassword);
        var second = await Error(unknownEmail);

        first.Code.Should().Be(ErrorCodes.InvalidCredentials);
        second.Code.Should().Be(first.Code);
        second.ErrorMessage.Should().Be(first.ErrorMessage);
    }

    [Fact]
    public async Task Logout_revokes_the_session_immediately()
    {
        var email = await RegisterAsync("logout@example.com");
        await VerifyAsync(email);

        var client = _host.CreateBrowser();
        var login = await LoginAsync(client, email);
        login.StatusCode.Should().Be(HttpStatusCode.OK);

        var csrf = ReadCookie(login, "ss_csrf")!;
        (await client.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);

        var logout = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/logout", new { allDevices = false }, csrf);
        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await client.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Unsafe_request_without_a_csrf_header_is_rejected()
    {
        var email = await RegisterAsync("csrf@example.com");
        await VerifyAsync(email);

        var client = _host.CreateBrowser();
        (await LoginAsync(client, email)).StatusCode.Should().Be(HttpStatusCode.OK);

        var response = await S1TestHost.PostAsJsonAsync(client, "/api/v1/account/switch-role", new { role = "Customer" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Error(response)).Code.Should().Be(ErrorCodes.CsrfFailed);
    }

    [Fact]
    public async Task Unsafe_request_from_a_foreign_origin_is_rejected()
    {
        var email = await RegisterAsync("origin@example.com");
        await VerifyAsync(email);

        var client = _host.CreateBrowser();
        var login = await LoginAsync(client, email);
        var csrf = ReadCookie(login, "ss_csrf")!;

        var foreignClient = _host.CreateBrowser(withOrigin: false);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/account/switch-role")
        {
            Content = JsonContent.Create(new { role = "Customer" }),
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf);
        request.Headers.Add("Origin", "https://evil.example");

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Password_reset_revokes_every_session()
    {
        var email = await RegisterAsync("reset@example.com");
        await VerifyAsync(email);

        var first = _host.CreateBrowser();
        var second = _host.CreateBrowser();
        (await LoginAsync(first, email)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await LoginAsync(second, email)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Recovery is anonymous: use a client without a session so no CSRF token is required.
        (await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/forgot-password", new { email }))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);

        var code = _host.Codes.CodeFor(email, VerificationPurpose.PasswordReset)!;
        var reset = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/reset-password",
            new { email, code, newPassword = "another long password" });

        reset.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await first.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await second.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/login",
                new { email, password = "another long password" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Admin_login_returns_a_challenge_and_no_session()
    {
        var email = await RegisterAsync("admin@example.com");
        await VerifyAsync(email);

        var user = _host.Identity.Users.Single(u => u.Email == email);
        _host.Identity.GrantRole(user.Id, Domain.Security.RoleCodes.Admin);

        var protector = new Infrastructure.Security.AesGcmSecretProtector(
            new Microsoft.Extensions.Configuration.ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:SecretEncryptionKey"] = Convert.ToBase64String(new byte[32]),
                })
                .Build());

        var secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
        var now = _host.Clock.UtcNow;
        user.SetTwoFactorSecret(protector.Protect(secret), now);
        user.EnableTwoFactor(now);

        var response = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/login",
            new { email, password = Password });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.Contains("Set-Cookie").Should().BeFalse("INV-05: no privileged session before the second factor");

        var body = await response.Content.ReadFromJsonAsync<AuthBody>();
        body!.Links.TwoFactorRequired.Should().BeTrue();
        body.Links.ChallengeId.Should().NotBeNull();
        body.Session.Should().BeNull();
    }

    [Fact]
    public async Task Two_factor_challenge_completes_the_login_with_a_valid_totp()
    {
        var email = await RegisterAsync("admin2fa@example.com");
        await VerifyAsync(email);

        var user = _host.Identity.Users.Single(u => u.Email == email);
        _host.Identity.GrantRole(user.Id, Domain.Security.RoleCodes.Admin);

        var protector = new Infrastructure.Security.AesGcmSecretProtector(
            new Microsoft.Extensions.Configuration.ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:SecretEncryptionKey"] = Convert.ToBase64String(new byte[32]),
                })
                .Build());

        var secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
        user.SetTwoFactorSecret(protector.Protect(secret), _host.Clock.UtcNow);
        user.EnableTwoFactor(_host.Clock.UtcNow);

        var login = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/login",
            new { email, password = Password });
        var challenge = (await login.Content.ReadFromJsonAsync<AuthBody>())!.Links.ChallengeId!.Value;

        var code = TotpCode(secret);

        var client = _host.CreateBrowser();
        var verify = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/verify-2fa",
            new { challengeId = challenge, code });

        verify.StatusCode.Should().Be(HttpStatusCode.OK);
        ReadCookie(verify, "ss_csrf").Should().NotBeNull();
        (await client.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>RFC 6238 code for the current step, computed independently of the service.</summary>
    private string TotpCode(string base32Secret)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bytes = new List<byte>();
        var buffer = 0;
        var bits = 0;

        foreach (var character in base32Secret)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(character);
            bits += 5;

            if (bits >= 8)
            {
                bytes.Add((byte)((buffer >> (bits - 8)) & 0xFF));
                bits -= 8;
            }
        }

        var counter = _host.Clock.UtcNow.ToUnixTimeSeconds() / 30;
        var counterBytes = new byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counterBytes, counter);

        using var hmac = new System.Security.Cryptography.HMACSHA1([.. bytes]);
        var hash = hmac.ComputeHash(counterBytes);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];

        return (binary % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task<string> RegisterAsync(string email)
    {
        var response = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/register", new
        {
            email,
            password = Password,
            displayName = "Test Person",
            accountType = "Individual",
            preferredLocale = "en",
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return email;
    }

    private async Task VerifyAsync(string email)
    {
        var code = _host.Codes.CodeFor(email, VerificationPurpose.EmailVerification);
        code.Should().NotBeNull();

        (await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/verify-email", new { email, code }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email) =>
        S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/login", new { email, password = Password });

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

    private static async Task<ErrorResponse> Error(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorResponse>())!;

    private sealed record AuthBody(IdentityBody User, SessionBody? Session, LinksBody Links);

    private sealed record LinksBody(bool? VerifyEmail, bool? TwoFactorRequired, Guid? ChallengeId);

    private sealed record SessionBody(Guid SessionId);

    private sealed record IdentityBody(string Email, bool EmailVerified, string[] Permissions);
}
