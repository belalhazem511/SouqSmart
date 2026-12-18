using System.Net;
using FluentAssertions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S9;

namespace SouqSmart.Tests.S10;

public sealed class S10RouteAccessTests
{
    private sealed record Fixture(
        S10TestHost Host,
        HttpClient CustomerA,
        string CsrfA,
        HttpClient CustomerB,
        string CsrfB,
        HttpClient Provider,
        string ProviderCsrf,
        Guid ProviderId,
        HttpClient OtherProvider,
        string OtherProviderCsrf,
        HttpClient Admin,
        string AdminCsrf,
        HttpClient AdminNo2Fa,
        string AdminNo2FaCsrf,
        Guid InstallationId,
        Guid ConsultationId);

    private static async Task<Fixture> BuildAsync()
    {
        var host = new S10TestHost();
        var (customerA, csrfA, userAId, profileAId) = await S10Support.CustomerAsync(host, "s10.access.a@example.com");
        var (customerB, csrfB, _, _) = await S10Support.CustomerAsync(host, "s10.access.b@example.com");
        var provider = await S10Support.ProviderAsync(host, "s10.access.provider@example.com", "Access Provider");
        var otherProvider = await S10Support.ProviderAsync(host, "s10.access.other@example.com", "Other Provider");
        var order = S10Support.SeedDeliveredOrder(host, userAId, profileAId, Guid.NewGuid());
        var date = S10Support.WorkingDate(host);

        var (createdInstallation, installationId, _) = await S10Support.CreateInstallationAsync(
            host, customerA, csrfA, order, date);
        createdInstallation.StatusCode.Should().Be(HttpStatusCode.Created);
        var (admin, adminCsrf, _) = await S10Support.AdminAsync(host, "s10.access.admin@example.com");
        (await S10Support.AssignAsync(admin, adminCsrf, installationId, provider.ProviderId)).StatusCode
            .Should().Be(HttpStatusCode.OK);

        var (createdConsultation, consultationId, _) = await S10Support.CreateConsultationAsync(
            customerA, csrfA, new
            {
                topic = "Design",
                description = "Access test consultation",
                preferredChannel = "Phone",
                contact = new { name = "Test", phone = "+201000000000" },
            });
        createdConsultation.StatusCode.Should().Be(HttpStatusCode.Created);

        var (adminNo2Fa, adminNo2FaCsrf) = await CompanyTestSupport.SignInAsync(host, "s10.access.admin2@example.com", RoleCodes.Admin);
        var adminNo2FaUser = host.Identity.Users.Single(user => user.Email == "s10.access.admin2@example.com");
        foreach (var session in host.Identity.Sessions.Where(session => session.UserId == adminNo2FaUser.Id))
        {
            session.SwitchActiveRole(Session.TwoFactorSetupRole, host.Clock.UtcNow);
        }

        return new Fixture(
            host, customerA, csrfA, customerB, csrfB,
            provider.Client, provider.Csrf, provider.ProviderId,
            otherProvider.Client, otherProvider.Csrf,
            admin, adminCsrf, adminNo2Fa, adminNo2FaCsrf,
            installationId, Guid.Parse(consultationId!));
    }

    [Fact]
    public async Task Every_s10_route_answers_401_without_a_session()
    {
        var f = await BuildAsync();
        using var anonymous = f.Host.CreateClient();
        var routes = new (HttpMethod Method, string Url, object? Body)[]
        {
            (HttpMethod.Get, "/api/v1/installations", null),
            (HttpMethod.Post, "/api/v1/installations", new { }),
            (HttpMethod.Get, $"/api/v1/installations/{f.InstallationId}", null),
            (HttpMethod.Post, $"/api/v1/installations/{f.InstallationId}/reschedule", new { }),
            (HttpMethod.Post, $"/api/v1/installations/{f.InstallationId}/confirm", new { }),
            (HttpMethod.Get, "/api/v1/consultations", null),
            (HttpMethod.Post, "/api/v1/consultations", new { }),
            (HttpMethod.Get, $"/api/v1/consultations/{f.ConsultationId}", null),
            (HttpMethod.Get, "/api/v1/admin/installations", null),
            (HttpMethod.Post, $"/api/v1/admin/installations/{f.InstallationId}/assign", new { }),
            (HttpMethod.Get, "/api/v1/provider/installations", null),
            (HttpMethod.Post, $"/api/v1/provider/installations/{f.InstallationId}/start", null),
            (HttpMethod.Post, $"/api/v1/provider/installations/{f.InstallationId}/complete", new { }),
            (HttpMethod.Post, $"/api/v1/provider/installations/{f.InstallationId}/fail", new { }),
        };

        foreach (var (method, url, body) in routes)
        {
            var response = await S9Http.SendAsync(anonymous, method, url, body);
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, $"{method} {url} must require a session");
        }
    }

    [Fact]
    public async Task Assigned_vendor_can_read_the_installation_for_its_own_vendor_order()
    {
        var host = new S10TestHost();
        var (customer, csrf, userId, profileId) = await S10Support.CustomerAsync(host, "s10.vendor.customer@example.com");
        var (vendorClient, vendorCsrf) = await CompanyTestSupport.SignInAsync(host, "s10.vendor.owner@example.com", RoleCodes.Vendor);
        var (company, _) = await host.SeedCompanyAsync("s10.vendor.owner@example.com", approved: true, nameEn: "Install Vendor");
        (await CompanyTestSupport.SwitchToVendorAsync(vendorClient, vendorCsrf, company.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        await S10Support.ProviderAsync(host, "s10.vendor.provider@example.com", "Vendor Test Provider");
        var order = S10Support.SeedDeliveredOrder(host, userId, profileId, company.Id);
        var (created, installationId, _) = await S10Support.CreateInstallationAsync(
            host, customer, csrf, order, S10Support.WorkingDate(host));
        created.StatusCode.Should().Be(HttpStatusCode.Created);

        (await vendorClient.GetAsync($"/api/v1/installations/{installationId}")).StatusCode.Should().Be(HttpStatusCode.OK);

        var (otherVendor, otherCsrf) = await CompanyTestSupport.SignInAsync(host, "s10.vendor.other@example.com", RoleCodes.Vendor);
        var (otherCompany, _) = await host.SeedCompanyAsync("s10.vendor.other@example.com", approved: true, nameEn: "Other Install Vendor");
        (await CompanyTestSupport.SwitchToVendorAsync(otherVendor, otherCsrf, otherCompany.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await otherVendor.GetAsync($"/api/v1/installations/{installationId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Staff_role_gets_403_on_every_s10_route()
    {
        var f = await BuildAsync();
        var (staff, staffCsrf) = await CompanyTestSupport.SignInAsync(
            f.Host, "s10.access.staff@example.com", RoleCodes.Staff);
        var routes = new (HttpMethod Method, string Url, object? Body)[]
        {
            (HttpMethod.Get, "/api/v1/installations", null),
            (HttpMethod.Post, "/api/v1/installations", new { }),
            (HttpMethod.Get, $"/api/v1/installations/{f.InstallationId}", null),
            (HttpMethod.Post, $"/api/v1/installations/{f.InstallationId}/reschedule", new { }),
            (HttpMethod.Post, $"/api/v1/installations/{f.InstallationId}/confirm", new { }),
            (HttpMethod.Get, "/api/v1/consultations", null),
            (HttpMethod.Post, "/api/v1/consultations", new { }),
            (HttpMethod.Get, $"/api/v1/consultations/{f.ConsultationId}", null),
            (HttpMethod.Get, "/api/v1/admin/installations", null),
            (HttpMethod.Post, $"/api/v1/admin/installations/{f.InstallationId}/assign", new { }),
            (HttpMethod.Get, "/api/v1/provider/installations", null),
            (HttpMethod.Post, $"/api/v1/provider/installations/{f.InstallationId}/start", null),
            (HttpMethod.Post, $"/api/v1/provider/installations/{f.InstallationId}/complete", new { }),
            (HttpMethod.Post, $"/api/v1/provider/installations/{f.InstallationId}/fail", new { }),
        };

        foreach (var (method, url, body) in routes)
        {
            var response = await S9Http.SendAsync(staff, method, url, body, staffCsrf);
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"staff {method} {url}");
        }
    }

    [Fact]
    public async Task Vendor_provider_and_admin_roles_have_no_cross_role_access()
    {
        var f = await BuildAsync();
        var (vendor, vendorCsrf) = await CompanyTestSupport.SignInAsync(f.Host, "s10.access.vendor@example.com", RoleCodes.Vendor);
        var (otherVendorCompany, _) = await f.Host.SeedCompanyAsync("s10.access.vendor@example.com", approved: true, nameEn: "Access Vendor");
        (await CompanyTestSupport.SwitchToVendorAsync(vendor, vendorCsrf, otherVendorCompany.Id)).StatusCode
            .Should().Be(HttpStatusCode.OK);

        // Vendor has customer permissions too: admin and provider routes stay forbidden.
        foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, "/api/v1/admin/installations", null),
            (HttpMethod.Post, $"/api/v1/admin/installations/{f.InstallationId}/assign", new { serviceProviderId = f.ProviderId }),
            (HttpMethod.Get, "/api/v1/provider/installations", null),
            (HttpMethod.Post, $"/api/v1/provider/installations/{f.InstallationId}/start", null),
        })
        {
            (await S9Http.SendAsync(vendor, method, url, body, vendorCsrf)).StatusCode
                .Should().Be(HttpStatusCode.Forbidden, $"vendor {method} {url}");
        }

        // Vendor as a customer sees only its own rows and 404 for another customer's row.
        (await vendor.GetAsync($"/api/v1/installations/{f.InstallationId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await vendor.GetAsync($"/api/v1/consultations/{f.ConsultationId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // A provider acts as a customer only; admin routes are forbidden and another customer's row is 404.
        (await f.Provider.GetAsync("/api/v1/admin/installations")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S9Http.SendAsync(
            f.Provider, HttpMethod.Post, $"/api/v1/admin/installations/{f.InstallationId}/assign",
            new { serviceProviderId = f.ProviderId }, f.ProviderCsrf)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await f.CustomerB.GetAsync($"/api/v1/installations/{f.InstallationId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Admin holds all permissions but has no provider row: provider mutation routes answer 404.
        foreach (var (url, body) in new (string, object?)[]
        {
            ($"/api/v1/provider/installations/{f.InstallationId}/start", null),
            ($"/api/v1/provider/installations/{f.InstallationId}/complete", new { evidenceFileId = Guid.NewGuid() }),
            ($"/api/v1/provider/installations/{f.InstallationId}/fail", new { reason = "x" }),
        })
        {
            (await S9Http.SendAsync(f.Admin, HttpMethod.Post, url, body, f.AdminCsrf)).StatusCode
                .Should().Be(HttpStatusCode.NotFound, $"admin {url}");
        }
    }

    [Fact]
    public async Task Ownership_role_and_admin_2fa_boundaries_match_the_contract()
    {
        var f = await BuildAsync();

        // A customer cannot call the admin or provider routes.
        foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, "/api/v1/admin/installations", null),
            (HttpMethod.Post, $"/api/v1/admin/installations/{f.InstallationId}/assign", new { serviceProviderId = f.ProviderId }),
            (HttpMethod.Get, "/api/v1/provider/installations", null),
            (HttpMethod.Post, $"/api/v1/provider/installations/{f.InstallationId}/start", null),
            (HttpMethod.Post, $"/api/v1/provider/installations/{f.InstallationId}/complete", new { evidenceFileId = Guid.NewGuid() }),
            (HttpMethod.Post, $"/api/v1/provider/installations/{f.InstallationId}/fail", new { reason = "x" }),
        })
        {
            var response = await S9Http.SendAsync(f.CustomerA, method, url, body, f.CsrfA);
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"customer {method} {url}");
        }

        // Another customer sees 404 on every route scoped to the owning customer.
        foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, $"/api/v1/installations/{f.InstallationId}", null),
            (HttpMethod.Post, $"/api/v1/installations/{f.InstallationId}/reschedule",
                new { preferredWindows = new[] { S10Support.Window(S10Support.WorkingDate(f.Host), 12, 14) }, reason = "x" }),
            (HttpMethod.Post, $"/api/v1/installations/{f.InstallationId}/confirm", new { satisfied = true }),
            (HttpMethod.Get, $"/api/v1/consultations/{f.ConsultationId}", null),
        })
        {
            var response = await S9Http.SendAsync(f.CustomerB, method, url, body, f.CsrfB);
            response.StatusCode.Should().Be(HttpStatusCode.NotFound, $"foreign customer {method} {url}");
        }

        var foreignList = await S9Http.JsonAsync(await f.CustomerB.GetAsync("/api/v1/installations"));
        foreignList.GetProperty("totalCount").GetInt32().Should().Be(0);
        var foreignConsultations = await S9Http.JsonAsync(await f.CustomerB.GetAsync("/api/v1/consultations"));
        foreignConsultations.GetProperty("totalCount").GetInt32().Should().Be(0);

        // Assigned provider reads the detail; another provider sees 404 and an empty queue.
        (await f.Provider.GetAsync($"/api/v1/installations/{f.InstallationId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await f.OtherProvider.GetAsync($"/api/v1/installations/{f.InstallationId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var otherQueue = await S9Http.JsonAsync(await f.OtherProvider.GetAsync("/api/v1/provider/installations"));
        otherQueue.GetProperty("totalCount").GetInt32().Should().Be(0);
        foreach (var (url, body) in new (string, object?)[]
        {
            ($"/api/v1/provider/installations/{f.InstallationId}/start", null),
            ($"/api/v1/provider/installations/{f.InstallationId}/complete", new { evidenceFileId = Guid.NewGuid() }),
            ($"/api/v1/provider/installations/{f.InstallationId}/fail", new { reason = "foreign" }),
        })
        {
            (await S9Http.SendAsync(f.OtherProvider, HttpMethod.Post, url, body, f.OtherProviderCsrf)).StatusCode
                .Should().Be(HttpStatusCode.NotFound, $"foreign provider {url}");
        }

        // Admin without a verified 2FA session (setup-only role) is refused.
        (await f.AdminNo2Fa.GetAsync("/api/v1/admin/installations")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S9Http.SendAsync(f.AdminNo2Fa, HttpMethod.Post, $"/api/v1/admin/installations/{f.InstallationId}/assign",
            new { serviceProviderId = f.ProviderId }, f.AdminNo2FaCsrf)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Admin with 2FA can list, read a consultation, and reach the confirm domain checks.
        (await f.Admin.GetAsync("/api/v1/admin/installations")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await f.Admin.GetAsync($"/api/v1/consultations/{f.ConsultationId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        var adminConfirm = await S9Http.SendAsync(
            f.Admin, HttpMethod.Post, $"/api/v1/installations/{f.InstallationId}/confirm",
            new { satisfied = true }, f.AdminCsrf);
        adminConfirm.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(adminConfirm)).Should().Be(ErrorCodes.InstallationCompletionEvidenceRequired);
    }
}
