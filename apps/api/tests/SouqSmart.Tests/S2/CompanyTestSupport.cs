using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;
using SouqSmart.Tests.S1;

namespace SouqSmart.Tests.S2;

/// <summary>Shared flow: register, verify the e-mail, sign in, and keep the CSRF token.</summary>
internal static class CompanyTestSupport
{
    public const string Password = "correct horse battery";

    public static async Task<(HttpClient Client, string Csrf)> SignInAsync(
        S2TestHost host,
        string email,
        string? role = null)
    {
        var client = host.CreateBrowser();

        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/register", new
        {
            email,
            password = Password,
            displayName = "Company Person",
            accountType = "Individual",
            preferredLocale = "en",
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        var code = host.Codes.CodeFor(email, VerificationPurpose.EmailVerification);
        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/auth/verify-email", new { email, code }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        // A fresh client: verifying the e-mail already set a session cookie, and a POST that
        // carries a cookie needs the CSRF header.
        var session = host.CreateBrowser();
        var login = await S1TestHost.PostAsJsonAsync(session, "/api/v1/auth/login", new { email, password = Password });
        login.StatusCode.Should().Be(HttpStatusCode.OK);

        // The role is granted **after** the sign-in: a privileged account without a second
        // factor would otherwise receive a setup-only session. Every request re-reads roles,
        // so the new role applies to the next call (INV-06).
        if (role is not null)
        {
            var user = host.Identity.Users.Single(candidate => candidate.Email == email);
            host.Identity.ReplaceRoles(user.Id, role);
        }

        return (session, ReadCookie(login, "ss_csrf")!);
    }

    /// <summary>Registers and signs in without a company role, for the admin tests.</summary>
    public static async Task<(HttpClient Client, string Csrf)> SignInAdminAsync(S2TestHost host, string email) =>
        await SignInAsync(host, email, RoleCodes.Admin);

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>())!;

    public static async Task<ErrorResponse> ErrorOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorResponse>())!;

    public static Task<HttpResponseMessage> PatchAsync<T>(HttpClient client, string url, T body, string? csrf = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, url)
        {
            Content = JsonContent.Create(body),
        };

        if (csrf is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", csrf);
        }

        return client.SendAsync(request);
    }

    public static Task<HttpResponseMessage> SwitchToVendorAsync(HttpClient client, string csrf, Guid? companyId = null) =>
        S1TestHost.PostAsJsonAsync(client, "/api/v1/account/switch-role", new { role = "Vendor", companyId }, csrf);

    public static string? ReadCookie(HttpResponseMessage response, string name)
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
}
