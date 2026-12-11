using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Tests.S1;

/// <summary>
/// A9 (Staff is not an Admin), INV-06 (role revalidated per request), INV-07 (own rows
/// only) and B-4 (no protected route answers an anonymous caller).
/// </summary>
public sealed class AuthorizationTests : IClassFixture<S1TestHost>
{
    private const string Password = "correct horse battery";

    private readonly S1TestHost _host;

    public AuthorizationTests(S1TestHost host) => _host = host;

    public static TheoryData<string, string> AnonymousProtectedRoutes => new()
    {
        { "GET", "/api/v1/auth/me" },
        { "GET", "/api/v1/account/profile" },
        { "PATCH", "/api/v1/account/profile" },
        { "POST", "/api/v1/account/switch-role" },
        { "POST", "/api/v1/account/deactivate" },
        { "GET", "/api/v1/account/addresses" },
        { "POST", "/api/v1/account/addresses" },
        { "PATCH", $"/api/v1/account/addresses/{Guid.NewGuid()}" },
        { "DELETE", $"/api/v1/account/addresses/{Guid.NewGuid()}" },
        { "GET", "/api/v1/notifications" },
        { "PATCH", $"/api/v1/notifications/{Guid.NewGuid()}/read" },
        { "POST", "/api/v1/auth/logout" },
        { "POST", "/api/v1/auth/2fa/setup" },
        { "POST", "/api/v1/auth/2fa/enable" },
        { "GET", "/api/v1/vendor/profile" },
        { "PATCH", "/api/v1/vendor/profile" },
        { "POST", "/api/v1/vendor/documents" },
        { "POST", "/api/v1/vendor/application" },
        { "POST", "/api/v1/vendor/application/reopen" },
        { "GET", "/api/v1/admin/companies" },
        { "POST", "/api/v1/admin/companies" },
        { "POST", $"/api/v1/admin/companies/{Guid.NewGuid()}/approve" },
        { "POST", $"/api/v1/admin/companies/{Guid.NewGuid()}/reject" },
        { "PATCH", $"/api/v1/admin/companies/{Guid.NewGuid()}/status" },
        { "POST", "/api/v1/files/uploads" },
        { "GET", $"/api/v1/files/{Guid.NewGuid()}" },
    };

    [Theory]
    [MemberData(nameof(AnonymousProtectedRoutes))]
    public async Task Anonymous_caller_gets_401_on_every_protected_route(string method, string url)
    {
        var client = _host.CreateBrowser();
        var request = new HttpRequestMessage(new HttpMethod(method), url);

        if (method is "PATCH" or "POST")
        {
            request.Content = JsonContent.Create(new { });
        }

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Staff_permissions_exclude_every_admin_capability()
    {
        var staff = Permissions.ForRoles([RoleCodes.Staff]);

        staff.Should().NotBeEmpty();
        staff.Should().NotContain(permission => permission.StartsWith("admin.", StringComparison.Ordinal));
        staff.Should().Contain(Permissions.StaffSupportQueue);
        staff.Should().NotContain(Permissions.AccountSwitchCustomer);
        staff.Count.Should().BeLessThan(Permissions.ForRoles([RoleCodes.Admin]).Count);
    }

    [Fact]
    public async Task Staff_caller_cannot_switch_role_and_gets_no_admin_permission_from_me()
    {
        var email = await RegisterAndLoginAsync(_host.CreateBrowser(), "staffer@example.com", RoleCodes.Staff);

        // A pure Staff account: registering as an individual would otherwise keep Customer.
        var staffUser = _host.Identity.Users.Single(u => u.Email == email);
        _host.Identity.ReplaceRoles(staffUser.Id, RoleCodes.Staff);

        var client = _host.CreateBrowser();
        var login = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/login", new { email, password = Password });
        var csrf = ReadCookie(login, "ss_csrf")!;

        var me = await client.GetAsync("/api/v1/auth/me");
        var identity = await me.Content.ReadFromJsonAsync<IdentityBody>();

        identity!.Permissions.Should().Contain(Permissions.StaffSupportQueue);
        identity.Permissions.Should().NotContain(Permissions.AdminCompaniesReview);

        var switchRole = await S1TestHost.PostAsJsonAsync(client, "/api/v1/account/switch-role", new { role = "Customer" }, csrf);

        switchRole.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_customer_cannot_read_another_customers_address()
    {
        var owner = await RegisterAndLoginAsync(_host.CreateBrowser(), "owner@example.com", RoleCodes.Customer);
        var ownerClient = _host.CreateBrowser();
        var ownerLogin = await S1TestHost.PostAsJsonAsync(ownerClient, "/api/v1/auth/login", new { email = owner, password = Password });
        var ownerCsrf = ReadCookie(ownerLogin, "ss_csrf")!;

        var created = await SendAsync<AddressBody>(ownerClient, HttpMethod.Post, "/api/v1/account/addresses", ownerCsrf, new
        {
            label = "Home",
            recipientName = "Owner",
            phone = "+201000000001",
            governorate = "Cairo",
            city = "Nasr City",
            line1 = "1 First Street",
        });

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var addressId = created.Body!.Id;

        var other = await RegisterAndLoginAsync(_host.CreateBrowser(), "intruder@example.com", RoleCodes.Customer);
        var otherClient = _host.CreateBrowser();
        var otherLogin = await S1TestHost.PostAsJsonAsync(otherClient, "/api/v1/auth/login", new { email = other, password = Password });
        var otherCsrf = ReadCookie(otherLogin, "ss_csrf")!;

        var forbiddenRead = await SendAsync<object>(otherClient, HttpMethod.Patch,
            $"/api/v1/account/addresses/{addressId}", otherCsrf, new { label = "Stolen" });

        var nonexistent = await SendAsync<object>(otherClient, HttpMethod.Patch,
            $"/api/v1/account/addresses/{Guid.NewGuid()}", otherCsrf, new { label = "Stolen" });

        // INV-07: another user's row is indistinguishable from a missing one.
        forbiddenRead.StatusCode.Should().Be(HttpStatusCode.NotFound);
        nonexistent.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var list = await otherClient.GetAsync("/api/v1/account/addresses");
        var addresses = await list.Content.ReadFromJsonAsync<List<AddressBody>>();
        addresses!.Should().BeEmpty();
    }

    [Fact]
    public async Task First_address_becomes_default_and_the_next_default_replaces_it()
    {
        var email = await RegisterAndLoginAsync(_host.CreateBrowser(), "addresses@example.com", RoleCodes.Customer);
        var client = _host.CreateBrowser();
        var login = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/login", new { email, password = Password });
        var csrf = ReadCookie(login, "ss_csrf")!;

        var first = await SendAsync<AddressBody>(client, HttpMethod.Post, "/api/v1/account/addresses", csrf, new
        {
            label = "Home",
            recipientName = "Person",
            phone = "+201000000002",
            governorate = "Cairo",
            city = "Maadi",
            line1 = "2 Second Street",
        });

        first.Body!.IsDefault.Should().BeTrue("the first address becomes the default");

        var second = await SendAsync<AddressBody>(client, HttpMethod.Post, "/api/v1/account/addresses", csrf, new
        {
            label = "Work",
            recipientName = "Person",
            phone = "+201000000003",
            governorate = "Giza",
            city = "Dokki",
            line1 = "3 Third Street",
            setAsDefault = true,
        });

        second.Body!.IsDefault.Should().BeTrue();

        var addresses = (await client.GetFromJsonAsync<List<AddressBody>>("/api/v1/account/addresses"))!;

        addresses.Count(address => address.IsDefault).Should().Be(1);
        addresses[0].Id.Should().Be(second.Body!.Id, "the default is listed first");

        var delete = await client.SendAsync(new HttpRequestMessage(
            HttpMethod.Delete, $"/api/v1/account/addresses/{first.Body!.Id}")
        {
            Headers = { { "X-CSRF-TOKEN", csrf } },
        });

        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Notifications_are_scoped_to_the_caller_and_mark_read_is_idempotent()
    {
        var email = await RegisterAndLoginAsync(_host.CreateBrowser(), "notify@example.com", RoleCodes.Customer);
        var client = _host.CreateBrowser();
        var login = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/login", new { email, password = Password });
        var csrf = ReadCookie(login, "ss_csrf")!;

        var user = _host.Identity.Users.Single(u => u.Email == email);
        var notification = Notification.Create(user.Id, "Welcome", "أهلاً", "Welcome", "مرحباً", "Welcome", DateTimeOffset.UtcNow);
        _host.Accounts.Notifications.Add(notification);

        var list = await client.GetFromJsonAsync<NotificationListBody>("/api/v1/notifications");
        list!.UnreadCount.Should().Be(1);
        list.Items.Should().HaveCount(1);

        var first = await SendAsync<NotificationBody>(client, HttpMethod.Patch,
            $"/api/v1/notifications/{notification.Id}/read", csrf, new { });
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        first.Body!.IsRead.Should().BeTrue();

        var second = await SendAsync<NotificationBody>(client, HttpMethod.Patch,
            $"/api/v1/notifications/{notification.Id}/read", csrf, new { });
        second.StatusCode.Should().Be(HttpStatusCode.OK);

        var foreign = await SendAsync<object>(client, HttpMethod.Patch,
            $"/api/v1/notifications/{Guid.NewGuid()}/read", csrf, new { });
        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Deactivation_revokes_the_session_and_blocks_login()
    {
        var email = await RegisterAndLoginAsync(_host.CreateBrowser(), "deactivate@example.com", RoleCodes.Customer);
        var client = _host.CreateBrowser();
        var login = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/login", new { email, password = Password });
        var csrf = ReadCookie(login, "ss_csrf")!;

        var response = await SendAsync<object>(client, HttpMethod.Post, "/api/v1/account/deactivate", csrf, new { reason = "done" });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await client.GetAsync("/api/v1/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var relogin = await S1TestHost.PostAsJsonAsync(_host.CreateBrowser(), "/api/v1/auth/login", new { email, password = Password });
        relogin.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await relogin.Content.ReadFromJsonAsync<ErrorResponse>())!.Code.Should().Be(ErrorCodes.AccountSuspended);
    }

    [Fact]
    public async Task Vulnerable_register_payload_cannot_grant_a_role()
    {
        var client = _host.CreateBrowser();
        var email = "escalate@example.com";

        await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/register", new
        {
            email,
            password = Password,
            displayName = "Escalate",
            accountType = "Individual",
            preferredLocale = "en",
            role = "Admin",
            roles = new[] { "Admin", "SuperAdmin" },
        });

        var user = _host.Identity.Users.Single(u => u.Email == email);
        var roles = await _host.Identity.GetRoleCodesAsync(user.Id, CancellationToken.None);

        // RACE-18: roles come from the store, never from the request body.
        roles.Should().BeEquivalentTo([RoleCodes.Customer]);
    }

    private async Task<string> RegisterAndLoginAsync(HttpClient client, string email, string roleCode)
    {
        var register = await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/register", new
        {
            email,
            password = Password,
            displayName = "Test Person",
            accountType = "Individual",
            preferredLocale = "en",
        });

        register.StatusCode.Should().Be(HttpStatusCode.Created);

        var code = _host.Codes.CodeFor(email, VerificationPurpose.EmailVerification);
        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/verify-email", new { email, code }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var user = _host.Identity.Users.Single(u => u.Email == email);

        if (roleCode != RoleCodes.Customer)
        {
            _host.Identity.GrantRole(user.Id, roleCode);
        }

        return email;
    }

    private static async Task<(HttpStatusCode StatusCode, T? Body)> SendAsync<T>(
        HttpClient client,
        HttpMethod method,
        string url,
        string csrf,
        object payload)
    {
        var request = new HttpRequestMessage(method, url)
        {
            Content = JsonContent.Create(payload),
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf);

        var response = await client.SendAsync(request);

        T? body = default;

        if (response.IsSuccessStatusCode
            && response.Content.Headers.ContentLength is not 0
            && response.StatusCode != HttpStatusCode.NoContent)
        {
            body = await response.Content.ReadFromJsonAsync<T>();
        }

        return (response.StatusCode, body);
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

    private sealed record AddressBody(Guid Id, bool IsDefault, string Label);

    private sealed record NotificationBody(Guid Id, bool IsRead);

    private sealed record NotificationListBody(NotificationBody[] Items, int UnreadCount);

    private sealed record IdentityBody(string[] Permissions);
}
