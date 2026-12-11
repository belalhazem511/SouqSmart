using System.Net;
using System.Net.Http.Json;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S1;

namespace SouqSmart.Tests.S2;

/// <summary>
/// The accepted file routes. No storage provider is chosen (OD-25), so a valid declaration
/// fails closed with `503 STORAGE_NOT_CONFIGURED`; the validation and the auth surface are real.
/// </summary>
public sealed class FileAssetTests
{
    [Fact]
    public async Task An_anonymous_caller_cannot_declare_an_upload()
    {
        await using var host = new S2TestHost();

        var response = await S1TestHost.PostAsJsonAsync(host.CreateBrowser(), "/api/v1/files/uploads", new
        {
            purpose = "CompanyDocument",
            fileName = "tax.pdf",
            mimeType = "application/pdf",
            sizeBytes = 1024,
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_mime_type_outside_the_purpose_list_is_refused()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "mime@example.com");

        var response = await S1TestHost.PostAsJsonAsync(client, "/api/v1/files/uploads", new
        {
            purpose = "CompanyDocument",
            fileName = "sheet.xlsx",
            mimeType = "application/vnd.ms-excel",
            sizeBytes = 1024,
        }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
        (await CompanyTestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.UnsupportedMediaType);
    }

    [Fact]
    public async Task A_file_over_the_purpose_cap_is_refused()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "large@example.com");

        var response = await S1TestHost.PostAsJsonAsync(client, "/api/v1/files/uploads", new
        {
            purpose = "CompanyDocument",
            fileName = "huge.pdf",
            mimeType = "application/pdf",
            sizeBytes = 40L * 1024 * 1024,
        }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await CompanyTestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.PayloadTooLarge);
    }

    [Fact]
    public async Task A_valid_declaration_fails_closed_while_storage_is_unconfigured()
    {
        await using var host = new S2TestHost();
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, "storage@example.com");

        var response = await S1TestHost.PostAsJsonAsync(client, "/api/v1/files/uploads", new
        {
            purpose = "CompanyDocument",
            fileName = "tax.pdf",
            mimeType = "application/pdf",
            sizeBytes = 2048,
        }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await CompanyTestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.StorageNotConfigured);

        // Nothing was written: a route that cannot deliver a target must not leave a row behind.
        host.Files.Assets.Should().BeEmpty();
    }

    [Fact]
    public async Task A_file_of_another_user_is_404()
    {
        await using var host = new S2TestHost();
        var (client, _) = await CompanyTestSupport.SignInAsync(host, "owner.a@example.com");
        await CompanyTestSupport.SignInAsync(host, "owner.b@example.com");

        var other = host.Identity.Users.Single(user => user.Email == "owner.b@example.com");
        var asset = host.SeedCompanyDocumentFile(other.Id);

        (await client.GetAsync($"/api/v1/files/{asset.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
