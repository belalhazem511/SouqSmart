using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Companies;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S1;

namespace SouqSmart.Tests.S2;

/// <summary>
/// A-6 and INV-02/INV-03: the vendor company comes from the session membership, is validated
/// again on every request, and a company the caller does not belong to is unreachable.
/// </summary>
public sealed class CompanyMembershipTests
{
    [Fact]
    public async Task Vendor_mode_without_a_membership_is_refused()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "no.company@example.com", Domain.Security.RoleCodes.Vendor);

        var response = await CompanyTestSupport.SwitchToVendorAsync(client, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await CompanyTestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.MembershipRequired);
    }

    [Fact]
    public async Task Vendor_mode_is_refused_for_an_archived_company()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "archived.owner@example.com");
        var (company, _) = await host.SeedCompanyAsync("archived.owner@example.com");

        company.Archive(host.Clock.UtcNow);

        var response = await CompanyTestSupport.SwitchToVendorAsync(client, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await CompanyTestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.CompanyNotActive);
    }

    [Fact]
    public async Task A_draft_company_can_enter_vendor_mode_to_finish_onboarding()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "onboarding.owner@example.com");
        await host.SeedCompanyAsync("onboarding.owner@example.com", approved: false);

        (await CompanyTestSupport.SwitchToVendorAsync(client, csrf)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/v1/vendor/profile")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Vendor_mode_binds_the_company_from_the_membership()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "approved.owner@example.com");
        var (company, _) = await host.SeedCompanyAsync("approved.owner@example.com");

        var response = await CompanyTestSupport.SwitchToVendorAsync(client, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await CompanyTestSupport.ReadAsync<SwitchRoleBody>(response);

        body.ActiveRole.Should().Be("Vendor");
        body.ActiveCompanyId.Should().Be(company.Id);

        var profile = await client.GetAsync("/api/v1/vendor/profile");

        profile.StatusCode.Should().Be(HttpStatusCode.OK);
        (await CompanyTestSupport.ReadAsync<VendorCompanyDto>(profile)).Company.Id.Should().Be(company.Id);
    }

    [Fact]
    public async Task A_customer_session_cannot_reach_a_vendor_route()
    {
        await using var host = new S2TestHost();
        var (client, _) = await CompanyTestSupport.SignInAsync(host, "still.customer@example.com");
        await host.SeedCompanyAsync("still.customer@example.com");

        // No switch: the session is still in customer mode, so the company context is absent.
        var response = await client.GetAsync("/api/v1/vendor/profile");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_company_id_the_caller_does_not_belong_to_is_not_accepted()
    {
        await using var host = new S2TestHost();
        var (client, csrf) =         await CompanyTestSupport.SignInAsync(host, "two.companies@example.com");
        await CompanyTestSupport.SignInAsync(host, "other.owner@example.com");

        await host.SeedCompanyAsync("two.companies@example.com", nameEn: "First Vendor");
        var (other, _) = await host.SeedCompanyAsync("other.owner@example.com", nameEn: "Second Vendor");

        var response = await CompanyTestSupport.SwitchToVendorAsync(client, csrf, other.Id);

        // A company the caller does not belong to is indistinguishable from a missing one.
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Removing_the_membership_ends_the_vendor_session()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "removed.member@example.com");
        var (company, userId) = await host.SeedCompanyAsync("removed.member@example.com");

        (await CompanyTestSupport.SwitchToVendorAsync(client, csrf)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/v1/vendor/profile")).StatusCode.Should().Be(HttpStatusCode.OK);

        var membership = host.Companies.Memberships.Single(candidate =>
            candidate.CompanyId == company.Id && candidate.UserAccountId == userId);

        host.Companies.Memberships.Remove(membership);

        // RACE-18: the chosen context no longer exists, so the session stops authenticating.
        (await client.GetAsync("/api/v1/vendor/profile")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Only_approved_companies_are_public()
    {
        await using var host = new S2TestHost();
        await CompanyTestSupport.SignInAsync(host, "public.owner@example.com");
        await CompanyTestSupport.SignInAsync(host, "draft.only@example.com");

        var (approved, _) = await host.SeedCompanyAsync("public.owner@example.com", nameEn: "Visible Vendor");
        var (draft, _) = await host.SeedCompanyAsync("draft.only@example.com", approved: false, nameEn: "Hidden Vendor");

        var list = await host.CreateBrowser().GetAsync("/api/v1/companies");

        list.StatusCode.Should().Be(HttpStatusCode.OK);

        var page = await CompanyTestSupport.ReadAsync<PaginatedResponse<CompanySummaryDto>>(list);

        page.Data.Select(row => row.Id).Should().Contain(approved.Id);
        page.Data.Select(row => row.Id).Should().NotContain(draft.Id);

        (await host.CreateBrowser().GetAsync($"/api/v1/companies/{draft.Id}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_company_is_reachable_by_slug_and_by_id()
    {
        await using var host = new S2TestHost();
        await CompanyTestSupport.SignInAsync(host, "slug.owner@example.com");
        var (company, _) = await host.SeedCompanyAsync("slug.owner@example.com", nameEn: "Slug Vendor");

        var byId = await host.CreateBrowser().GetAsync($"/api/v1/companies/{company.Id}");
        var bySlug = await host.CreateBrowser().GetAsync($"/api/v1/companies/{company.Slug}");

        byId.StatusCode.Should().Be(HttpStatusCode.OK);
        bySlug.StatusCode.Should().Be(HttpStatusCode.OK);

        (await CompanyTestSupport.ReadAsync<CompanyDetailDto>(bySlug)).Id.Should().Be(company.Id);
    }

    [Fact]
    public async Task A_suspended_company_disappears_from_the_public_surface()
    {
        await using var host = new S2TestHost();
        await CompanyTestSupport.SignInAsync(host, "suspend.owner@example.com");
        var (company, _) = await host.SeedCompanyAsync("suspend.owner@example.com", nameEn: "Suspended Vendor");

        company.Suspend(host.Clock.UtcNow);

        (await host.CreateBrowser().GetAsync($"/api/v1/companies/{company.Id}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
    }

    private sealed record SwitchRoleBody(string ActiveRole, Guid? ActiveCompanyId);
}
