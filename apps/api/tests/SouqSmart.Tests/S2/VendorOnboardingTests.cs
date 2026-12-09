using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Features.Companies;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S1;
using Domain = SouqSmart.Domain.Security;

namespace SouqSmart.Tests.S2;

/// <summary>
/// The vendor half of S2: documents, submission, the review lock, and the reopen route (PA-03).
/// </summary>
public sealed class VendorOnboardingTests
{
    [Fact]
    public async Task Submission_requires_the_required_documents()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "nodocs@example.com");
        await host.SeedCompanyAsync("nodocs@example.com", approved: false);
        await CompanyTestSupport.SwitchToVendorAsync(client, csrf);

        var response = await S1TestHost.PostAsJsonAsync(client, "/api/v1/vendor/application",
            new { confirmAccuracy = true }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CompanyTestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.DocumentRequired);
    }

    [Fact]
    public async Task A_document_of_another_company_cannot_be_attached()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "attach@example.com");
        await host.SeedCompanyAsync("attach@example.com", approved: false);
        await CompanyTestSupport.SwitchToVendorAsync(client, csrf);

        // This file is not a company document owned by a member of the caller's company.
        var forbidden = host.SeedCompanyDocumentFile(Guid.NewGuid());
        host.Files.IsCompanyDocumentOf = (_, _) => false;

        var response = await S1TestHost.PostAsJsonAsync(client, "/api/v1/vendor/documents",
            new { type = "CommercialRegister", fileAssetId = forbidden.Id }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        (await CompanyTestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task A_draft_is_submitted_then_the_profile_is_locked()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "submit@example.com");
        var (company, ownerId) = await host.SeedCompanyAsync("submit@example.com", approved: false);
        await CompanyTestSupport.SwitchToVendorAsync(client, csrf);

        foreach (var type in Company.RequiredDocuments)
        {
            var file = host.SeedCompanyDocumentFile(ownerId);

            (await S1TestHost.PostAsJsonAsync(client, "/api/v1/vendor/documents",
                new { type = type.ToString(), fileAssetId = file.Id }, csrf))
                .StatusCode.Should().Be(HttpStatusCode.Created);
        }

        var submit = await S1TestHost.PostAsJsonAsync(client, "/api/v1/vendor/application",
            new { confirmAccuracy = true }, csrf);

        submit.StatusCode.Should().Be(HttpStatusCode.OK);
        (await CompanyTestSupport.ReadAsync<ApplicationStatusDto>(submit)).Status.Should().Be("PendingReview");

        // A reviewer must never approve a moving target.
        var patch = await CompanyTestSupport.PatchAsync(client, "/api/v1/vendor/profile", new { nameEn = "Renamed Vendor" }, csrf);
        patch.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CompanyTestSupport.ErrorOf(patch)).Code.Should().Be(ErrorCodes.IllegalStateTransition);

        var again = await S1TestHost.PostAsJsonAsync(client, "/api/v1/vendor/application",
            new { confirmAccuracy = true }, csrf);

        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CompanyTestSupport.ErrorOf(again)).Code.Should().Be(ErrorCodes.ApplicationAlreadySubmitted);

        company.Status.Should().Be(CompanyStatus.PendingReview);
    }

    [Fact]
    public async Task A_rejected_application_is_reopened_before_it_can_be_submitted_again()
    {
        await using var host = new S2TestHost();
        var (ownerClient, ownerCsrf) = await CompanyTestSupport.SignInAsync(host, "reopen.owner@example.com");
        var (company, _) = await host.SeedCompanyAsync("reopen.owner@example.com", approved: false);
        await CompanyTestSupport.SwitchToVendorAsync(ownerClient, ownerCsrf);

        // An admin rejects a pending application.
        company.Submit(host.Clock.UtcNow);

        var (adminClient, adminCsrf) = await CompanyTestSupport.SignInAdminAsync(host, "reviewer@example.com");

        var reject = await S1TestHost.PostAsJsonAsync(adminClient, $"/api/v1/admin/companies/{company.Id}/reject",
            new { reasonCode = "DocumentsInvalid", reasonAr = "مستندات غير صحيحة", reasonEn = "Invalid documents" }, adminCsrf);

        reject.StatusCode.Should().Be(HttpStatusCode.OK);

        // Rejected -> PendingReview directly is not legal: reopen first (A-1, PA-03).
        var direct = await S1TestHost.PostAsJsonAsync(ownerClient, "/api/v1/vendor/application",
            new { confirmAccuracy = true }, ownerCsrf);

        direct.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CompanyTestSupport.ErrorOf(direct)).Code.Should().Be(ErrorCodes.IllegalStateTransition);

        var reopen = await S1TestHost.PostAsJsonAsync(ownerClient, "/api/v1/vendor/application/reopen", new { }, ownerCsrf);

        reopen.StatusCode.Should().Be(HttpStatusCode.OK);
        (await CompanyTestSupport.ReadAsync<ApplicationStatusDto>(reopen)).Status.Should().Be("Draft");

        company.Status.Should().Be(CompanyStatus.Draft);
    }

    [Fact]
    public async Task The_vendor_profile_is_readable_in_every_state()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "readable@example.com");
        var (company, _) = await host.SeedCompanyAsync("readable@example.com");
        await CompanyTestSupport.SwitchToVendorAsync(client, csrf);

        company.Suspend(host.Clock.UtcNow);

        // The vendor must still be able to see why, even when suspended.
        var profile = await client.GetAsync("/api/v1/vendor/profile");

        profile.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await CompanyTestSupport.ReadAsync<VendorCompanyDto>(profile);

        body.Application.Status.Should().Be("Suspended");
        body.SellingPaused.Should().BeTrue();

        // A write is refused while suspended.
        var patch = await CompanyTestSupport.PatchAsync(client, "/api/v1/vendor/profile", new { nameEn = "Nope" }, csrf);
        patch.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_medical_document_type_outside_the_list_is_a_validation_error()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "badtype@example.com");
        await host.SeedCompanyAsync("badtype@example.com", approved: false);
        await CompanyTestSupport.SwitchToVendorAsync(client, csrf);

        var response = await S1TestHost.PostAsJsonAsync(client, "/api/v1/vendor/documents",
            new { type = "Passport", fileAssetId = Guid.NewGuid() }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
