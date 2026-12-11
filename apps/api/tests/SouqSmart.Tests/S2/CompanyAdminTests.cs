using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Companies;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Tests.S1;

namespace SouqSmart.Tests.S2;

/// <summary>
/// The admin half: review permissions, the create-then-review path (never a privileged
/// bypass), approve/reject, and the status actions with their role split.
/// </summary>
public sealed class CompanyAdminTests
{
    [Fact]
    public async Task Staff_cannot_read_the_company_review_list()
    {
        await using var host = new S2TestHost();
        var (client, _) = await CompanyTestSupport.SignInAsync(host, "staff.reader@example.com", RoleCodes.Staff);

        var response = await client.GetAsync("/api/v1/admin/companies");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_admin_creates_a_draft_with_an_owner_and_never_an_approval()
    {
        await using var host = new S2TestHost();
        var (_, _) = await CompanyTestSupport.SignInAsync(host, "new.owner@example.com");

        var owner = host.Identity.Users.Single(user => user.Email == "new.owner@example.com");
        var (adminClient, adminCsrf) = await CompanyTestSupport.SignInAdminAsync(host, "creator@example.com");

        var response = await S1TestHost.PostAsJsonAsync(adminClient, "/api/v1/admin/companies", new
        {
            nameAr = "شركة جديدة",
            nameEn = "Brand New Company",
            companyTypeId = host.Companies.Types[0].Id,
            email = "contact@brandnew.example",
            phone = "+201000000111",
            ownerUserId = owner.Id,
            skipApplication = false,
        }, adminCsrf);

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var created = await CompanyTestSupport.ReadAsync<AdminCompanyDto>(response);

        created.Status.Should().Be("Draft");

        host.Companies.Memberships.Should().Contain(membership =>
            membership.CompanyId == created.Id
            && membership.UserAccountId == owner.Id
            && membership.IsOwner);

        (await host.Identity.GetRoleCodesAsync(owner.Id, default)).Should().Contain(RoleCodes.Vendor);
    }

    [Fact]
    public async Task An_admin_created_company_cannot_skip_the_application()
    {
        await using var host = new S2TestHost();
        await CompanyTestSupport.SignInAsync(host, "skip.owner@example.com");

        var owner = host.Identity.Users.Single(user => user.Email == "skip.owner@example.com");
        var (adminClient, adminCsrf) = await CompanyTestSupport.SignInAdminAsync(host, "skipper@example.com");

        var response = await S1TestHost.PostAsJsonAsync(adminClient, "/api/v1/admin/companies", new
        {
            nameAr = "شركة",
            nameEn = "Skip Company",
            companyTypeId = host.Companies.Types[0].Id,
            email = "contact@skip.example",
            phone = "+201000000112",
            ownerUserId = owner.Id,
            skipApplication = true,
        }, adminCsrf);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Approval_makes_the_company_public()
    {
        await using var host = new S2TestHost();
        var (ownerClient, ownerCsrf) = await CompanyTestSupport.SignInAsync(host, "approve.me@example.com");
        var (company, _) = await host.SeedCompanyAsync("approve.me@example.com", approved: false, nameEn: "Approval Vendor");
        await CompanyTestSupport.SwitchToVendorAsync(ownerClient, ownerCsrf);

        var ownerId = host.Identity.Users.Single(user => user.Email == "approve.me@example.com").Id;

        foreach (var type in Company.RequiredDocuments)
        {
            var file = host.SeedCompanyDocumentFile(ownerId);

            (await S1TestHost.PostAsJsonAsync(ownerClient, "/api/v1/vendor/documents",
                new { type = type.ToString(), fileAssetId = file.Id }, ownerCsrf))
                .StatusCode.Should().Be(HttpStatusCode.Created);
        }

        (await S1TestHost.PostAsJsonAsync(ownerClient, "/api/v1/vendor/application",
            new { confirmAccuracy = true }, ownerCsrf)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await host.CreateBrowser().GetAsync($"/api/v1/companies/{company.Id}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "a company in review is not public");

        var (adminClient, adminCsrf) = await CompanyTestSupport.SignInAdminAsync(host, "approver@example.com");

        var approve = await S1TestHost.PostAsJsonAsync(adminClient, $"/api/v1/admin/companies/{company.Id}/approve",
            new { note = "Looks good" }, adminCsrf);

        approve.StatusCode.Should().Be(HttpStatusCode.OK);
        (await CompanyTestSupport.ReadAsync<AdminCompanyDto>(approve)).Status.Should().Be("Approved");

        (await host.CreateBrowser().GetAsync($"/api/v1/companies/{company.Id}")).StatusCode
            .Should().Be(HttpStatusCode.OK);

        // The owner was notified, and the decision is audited.
        host.Companies.Notifications.Should().Contain(notification => notification.Type == "CompanyApproved");
        host.Companies.AuditEntries.Should().Contain(entry => entry.Action == "CompanyApproved");
    }

    [Fact]
    public async Task Rejection_needs_both_reason_languages()
    {
        await using var host = new S2TestHost();
        var (ownerClient, ownerCsrf) = await CompanyTestSupport.SignInAsync(host, "reject.me@example.com");
        var (company, _) = await host.SeedCompanyAsync("reject.me@example.com", approved: false);
        await CompanyTestSupport.SwitchToVendorAsync(ownerClient, ownerCsrf);

        company.Submit(host.Clock.UtcNow);

        var (adminClient, adminCsrf) = await CompanyTestSupport.SignInAdminAsync(host, "rejector@example.com");

        var response = await S1TestHost.PostAsJsonAsync(adminClient, $"/api/v1/admin/companies/{company.Id}/reject",
            new { reasonCode = "Duplicate", reasonAr = "مكرر", reasonEn = "" }, adminCsrf);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        company.Status.Should().Be(CompanyStatus.PendingReview);
    }

    [Fact]
    public async Task Suspend_is_an_admin_action_and_reinstate_is_a_super_admin_action()
    {
        await using var host = new S2TestHost();
        await CompanyTestSupport.SignInAsync(host, "status.owner@example.com");
        var (company, _) = await host.SeedCompanyAsync("status.owner@example.com", nameEn: "Status Vendor");

        var (adminClient, adminCsrf) = await CompanyTestSupport.SignInAdminAsync(host, "status.admin@example.com");

        var suspend = await CompanyTestSupport.PatchAsync(adminClient, $"/api/v1/admin/companies/{company.Id}/status", new { action = "Suspend", reason = "Policy review" }, adminCsrf);

        suspend.StatusCode.Should().Be(HttpStatusCode.OK);
        company.Status.Should().Be(CompanyStatus.Suspended);

        var reinstate = await CompanyTestSupport.PatchAsync(adminClient, $"/api/v1/admin/companies/{company.Id}/status", new { action = "Reinstate", reason = "Resolved" }, adminCsrf);

        reinstate.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        company.Status.Should().Be(CompanyStatus.Suspended);
    }

    [Fact]
    public async Task A_super_admin_can_reinstate_and_archive()
    {
        await using var host = new S2TestHost();
        await CompanyTestSupport.SignInAsync(host, "super.owner@example.com");
        var (company, _) = await host.SeedCompanyAsync("super.owner@example.com", nameEn: "Super Vendor");

        var (superClient, superCsrf) = await CompanyTestSupport.SignInAsync(
            host, "root@example.com", RoleCodes.SuperAdmin);

        company.Suspend(host.Clock.UtcNow);

        (await CompanyTestSupport.PatchAsync(superClient, $"/api/v1/admin/companies/{company.Id}/status", new { action = "Reinstate", reason = "Resolved" }, superCsrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        company.Status.Should().Be(CompanyStatus.Approved);

        (await CompanyTestSupport.PatchAsync(superClient, $"/api/v1/admin/companies/{company.Id}/status", new { action = "Archive", reason = "Closed" }, superCsrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        company.Status.Should().Be(CompanyStatus.Archived);
        (await host.CreateBrowser().GetAsync($"/api/v1/companies/{company.Id}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task The_review_list_is_filterable_by_status()
    {
        await using var host = new S2TestHost();
        await CompanyTestSupport.SignInAsync(host, "list.owner@example.com");
        await host.SeedCompanyAsync("list.owner@example.com", nameEn: "Listed Vendor");

        var (adminClient, _) = await CompanyTestSupport.SignInAdminAsync(host, "lister@example.com");

        var approved = await adminClient.GetAsync("/api/v1/admin/companies?status=Approved");
        var pending = await adminClient.GetAsync("/api/v1/admin/companies?awaitingReview=true");

        approved.StatusCode.Should().Be(HttpStatusCode.OK);
        (await CompanyTestSupport.ReadAsync<PaginatedResponse<AdminCompanyDto>>(approved)).Data
            .Should().Contain(row => row.Status == "Approved");

        (await CompanyTestSupport.ReadAsync<PaginatedResponse<AdminCompanyDto>>(pending)).Data
            .Should().BeEmpty();
    }
}
