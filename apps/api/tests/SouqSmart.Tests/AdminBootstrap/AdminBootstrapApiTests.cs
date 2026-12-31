using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Features.Authentication;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.AdminBootstrap;
using SouqSmart.Tests.S1;

namespace SouqSmart.Tests.AdminBootstrap;

/// <summary>
/// Real API end-to-end proof: the account created by the tool signs in through the HTTP API,
/// is refused an admin route before enrolling 2FA, then enrols a real TOTP code computed by the
/// test (never seeded), passes the real challenge and reaches an admin route.
/// </summary>
[Trait("Category", "Database")]
public sealed class AdminBootstrapApiTests(AdminBootstrapTemplate template) : IClassFixture<AdminBootstrapTemplate>
{
    private const string Password = "Api-Sentinel-Pass-55f2";

    private readonly AdminBootstrapTemplate _template = template;

    [Fact]
    public async Task Bootstrapped_admin_is_blocked_before_2fa_enrolment_then_reaches_an_admin_route()
    {
        await using var database = await AdminBootstrapTestDatabase.CreateAsync(_template);
        var email = $"admin-bootstrap-api-{Guid.NewGuid():N}@example.test";
        var local = email.Split('@')[0];

        var tool = await AdminBootstrapToolProcess.RunAsync(database.ConnectionString, email, Password);
        tool.ExitCode.Should().Be(AdminBootstrapCli.ExitSuccess, tool.StandardOutput + tool.StandardError);
        (tool.StandardOutput + tool.StandardError).Should().NotContain(email).And.NotContain(local).And.NotContain(Password);

        using var host = new AdminBootstrapApiHost(database.ConnectionString);
        var browser = new AdminBootstrapBrowser(host);

        // 1. Sign in before enrolment: a setup-only session, no roles, no permissions.
        var login = await browser.SendAsync(HttpMethod.Post, "/api/v1/auth/login", new { email, password = Password });
        var loginText = await login.Content.ReadAsStringAsync();
        login.StatusCode.Should().Be(HttpStatusCode.OK, loginText);
        var loginJson = JsonDocument.Parse(loginText).RootElement.Clone();
        var setupUser = loginJson.GetProperty("user");
        setupUser.GetProperty("activeRole").GetString().Should().Be(Session.TwoFactorSetupRole);
        setupUser.GetProperty("roles").GetArrayLength().Should().Be(0);
        setupUser.GetProperty("permissions").GetArrayLength().Should().Be(0);
        browser.SessionCookie.Should().NotBeNull("the setup-only session is a real session");
        loginJson.GetProperty("session").ValueKind.Should().Be(JsonValueKind.Object);

        // 2. Before enrolling 2FA an admin route answers the contract's 2FA-required refusal (403).
        var beforeEnrolment = await browser.SendAsync(HttpMethod.Get, "/api/v1/admin/companies");
        beforeEnrolment.StatusCode.Should().Be(HttpStatusCode.Forbidden,
            "a setup-only session holds no permission, so admin routes stay closed until 2FA is enrolled");

        // 3. Enrol 2FA through the real API: secret from setup, code computed here, enable.
        var setup = await browser.SendAsync(HttpMethod.Post, "/api/v1/auth/2fa/setup", new { });
        var setupText = await setup.Content.ReadAsStringAsync();
        setup.StatusCode.Should().Be(HttpStatusCode.OK, setupText);
        var secret = JsonDocument.Parse(setupText).RootElement.GetProperty("secret").GetString()!;
        secret.Should().NotBeNullOrWhiteSpace();

        var enableCode = S1TestHost.TotpCode(secret, DateTimeOffset.UtcNow);
        var enable = await browser.SendAsync(HttpMethod.Post, "/api/v1/auth/2fa/enable", new { code = enableCode });
        var enableText = await enable.Content.ReadAsStringAsync();
        enable.StatusCode.Should().Be(HttpStatusCode.OK, enableText);
        JsonDocument.Parse(enableText).RootElement.GetProperty("recoveryCodes").GetArrayLength()
            .Should().Be(RecoveryCodeGenerator.CodeCount);
        browser.SessionCookie.Should().BeNull("enrolment revokes the setup session");

        await using (var mid = database.CreateContext())
        {
            var stored = await mid.UserAccounts.AsNoTracking().SingleAsync(u => u.Email == email);
            stored.TwoFactorEnabled.Should().BeTrue();
            stored.TwoFactorSecretEncrypted.Should().NotBeNull().And.NotBe(secret);
        }

        // 4. Sign in again: the API answers with the 2FA challenge and no session.
        var secondLogin = await browser.SendAsync(HttpMethod.Post, "/api/v1/auth/login", new { email, password = Password });
        var secondText = await secondLogin.Content.ReadAsStringAsync();
        secondLogin.StatusCode.Should().Be(HttpStatusCode.OK, secondText);
        var secondJson = JsonDocument.Parse(secondText).RootElement.Clone();
        secondJson.GetProperty("session").ValueKind.Should().Be(JsonValueKind.Null);
        secondJson.GetProperty("links").GetProperty("twoFactorRequired").GetBoolean().Should().BeTrue();
        var challengeId = secondJson.GetProperty("links").GetProperty("challengeId").GetGuid();
        browser.SessionCookie.Should().BeNull();

        // 5. Verify with a TOTP code for the next step (the enrolment consumed the current step).
        var step = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        var verifyCode = S1TestHost.TotpCode(secret, DateTimeOffset.FromUnixTimeSeconds((step + 1) * 30 + 5));
        var verify = await browser.SendAsync(HttpMethod.Post, "/api/v1/auth/verify-2fa",
            new { challengeId, code = verifyCode });
        var verifyText = await verify.Content.ReadAsStringAsync();
        verify.StatusCode.Should().Be(HttpStatusCode.OK, verifyText);
        var verifiedJson = JsonDocument.Parse(verifyText).RootElement.Clone();
        verifiedJson.GetProperty("user").GetProperty("roles").EnumerateArray().Select(item => item.GetString())
            .Should().Contain(RoleCodes.Admin);
        browser.SessionCookie.Should().NotBeNull();

        // 6. The admin route now works.
        var adminRoute = await browser.SendAsync(HttpMethod.Get, "/api/v1/admin/companies");
        adminRoute.StatusCode.Should().Be(HttpStatusCode.OK, await adminRoute.Content.ReadAsStringAsync());

        // 7. The bootstrap audit row exists and no admin-visible value leaked into it.
        await using var db = database.CreateContext();
        var audit = await db.AuditLogs.AsNoTracking().SingleAsync(a => a.Action == AdminBootstrapAudit.Action);
        audit.ActorUserId.Should().BeNull();
        audit.ActorRole.Should().Be(AdminBootstrapAudit.ActorRole);
        audit.EntityType.Should().Be(nameof(UserAccount));
        audit.Data.Should().Contain("emailVerified");
        audit.Data.Should().NotContain(email).And.NotContain(local).And.NotContain(Password).And.NotContain(secret);

        var admin = await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Email == email);
        audit.EntityId.Should().Be(admin.Id.ToString());
        (await db.UserRoles.AsNoTracking().CountAsync(link => link.UserId == admin.Id)).Should().Be(1);
    }
}
