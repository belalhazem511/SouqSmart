using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Security;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;

namespace SouqSmart.Tests.S4;

/// <summary>The sign-in, company-context and body helpers the S4 tests share.</summary>
internal static class S4TestSupport
{
    public static async Task<(HttpClient Client, string Csrf, Company Company, Guid OwnerId)> VendorAsync(
        S4TestHost host,
        string email,
        bool approved = true)
    {
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, email, RoleCodes.Vendor);
        var (company, ownerId) = await host.SeedCompanyAsync(email, approved);

        (await CompanyTestSupport.SwitchToVendorAsync(client, csrf, company.Id))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        return (client, csrf, company, ownerId);
    }

    public static Task<(HttpClient Client, string Csrf)> AdminAsync(S4TestHost host, string email) =>
        CompanyTestSupport.SignInAsync(host, email, RoleCodes.Admin);

    /// <summary>A signed-in customer with no company context.</summary>
    public static Task<(HttpClient Client, string Csrf)> CustomerAsync(S4TestHost host, string email) =>
        CompanyTestSupport.SignInAsync(host, email);

    public static Task<HttpResponseMessage> PostAsync<T>(
        HttpClient client,
        string url,
        T body,
        string? csrf = null) =>
        S1TestHost.PostAsJsonAsync(client, url, body, csrf);

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>())!;

    public static async Task<ErrorResponse> ErrorOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorResponse>())!;

    /// <summary>A minimal valid create body; a test overrides only what it means to test.</summary>
    public static object ProductBody(
        Guid categoryId,
        Guid fileAssetId,
        string nameEn = "New phone",
        string sku = "NEW-SKU-1",
        bool submitForReview = false,
        Guid? brandId = null) => new
    {
        nameAr = $"{nameEn} عربي",
        nameEn,
        shortDescriptionAr = "وصف قصير",
        shortDescriptionEn = "Short description",
        descriptionAr = "وصف كامل",
        descriptionEn = "Full description",
        brandId,
        categoryId,
        submitForReview,
        variants = new[]
        {
            new
            {
                sku,
                barcode = (string?)null,
                nameAr = $"{nameEn} عربي",
                nameEn,
                isDefault = true,
                attributes = new Dictionary<string, string>(),
            },
        },
        media = new[]
        {
            new { fileAssetId, altAr = (string?)null, altEn = (string?)null, isPrimary = true },
        },
    };

    public static object ImportBody(Guid fileAssetId, params object[] rows) => new
    {
        fileAssetId,
        format = "Csv",
        rows,
    };

    public static object ImportRow(Guid categoryId, int row, string nameEn, string sku) => new
    {
        row,
        nameAr = $"{nameEn} عربي",
        nameEn,
        shortDescriptionAr = "وصف قصير",
        shortDescriptionEn = "Short description",
        descriptionAr = "وصف كامل",
        descriptionEn = "Full description",
        brandId = (Guid?)null,
        categoryId,
        sku,
        barcode = (string?)null,
        attributes = new Dictionary<string, string>(),
    };
}
