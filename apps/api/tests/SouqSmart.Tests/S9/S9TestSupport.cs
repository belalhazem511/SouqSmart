using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Security;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;

namespace SouqSmart.Tests.S9;

internal static class S9Http
{
    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    public static async Task<string> TextAsync(HttpResponseMessage response) => await response.Content.ReadAsStringAsync();

    public static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        object? body = null,
        string? csrf = null,
        string? ifMatch = null,
        string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (csrf is not null) request.Headers.Add("X-CSRF-TOKEN", csrf);
        if (ifMatch is not null) request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        if (idempotencyKey is not null) request.Headers.Add("Idempotency-Key", idempotencyKey);
        return await client.SendAsync(request);
    }

    public static string? Etag(HttpResponseMessage response) =>
        response.Headers.TryGetValues("ETag", out var values) ? values.FirstOrDefault() : null;

    public static async Task<string> ErrorCodeAsync(HttpResponseMessage response)
    {
        var json = await JsonAsync(response);
        return json.TryGetProperty("error", out var error) && error.TryGetProperty("code", out var code)
            ? code.GetString() ?? string.Empty
            : json.TryGetProperty("code", out var flat) ? flat.GetString() ?? string.Empty : string.Empty;
    }
}

internal static class S9Support
{
    public static (PropertyType PropertyType, RoomType RoomType, Category Category) SeedReferenceData(S9TestHost host)
    {
        var propertyType = PropertyType.Create("apartment", "شقة", "Apartment", 1, host.Clock.UtcNow);
        var roomType = RoomType.Create("kitchen", "مطبخ", "Kitchen", 1, host.Clock.UtcNow);
        host.Quotations.PropertyTypes.Add(propertyType);
        host.Quotations.RoomTypes.Add(roomType);
        var category = Category.Create(null, "air-conditioning", "تكييف", "Air conditioning", null, null, null, 0, host.Clock.UtcNow);
        host.Catalog.Categories.Add(category);
        return (propertyType, roomType, category);
    }

    public static object CreateBody(Guid propertyTypeId, Guid roomTypeId, Guid categoryId) => new
    {
        propertyTypeId,
        address = new { governorateId = "Cairo", cityId = "Cairo", line1 = "1 Secret Street", building = "7", notes = "secret note" },
        rooms = new[]
        {
            new
            {
                roomTypeId,
                nameAr = "مطبخ",
                nameEn = "Kitchen",
                items = new[]
                {
                    new { descriptionAr = "مكيف سبليت", descriptionEn = "Split air conditioner", categoryId, quantity = 1 },
                },
            },
        },
    };

    public static async Task<(HttpClient Client, string Csrf)> VendorAsync(S9TestHost host, string email, string nameEn)
    {
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, email, RoleCodes.Vendor);
        var (company, _) = await host.SeedCompanyAsync(email, approved: true, nameEn: nameEn);
        (await CompanyTestSupport.SwitchToVendorAsync(client, csrf, company.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        return (client, csrf);
    }

    public static async Task<(HttpClient Client, string Csrf)> CustomerAsync(S9TestHost host, string email) =>
        await CompanyTestSupport.SignInAsync(host, email);

    public static async Task<(Guid RequestId, Guid ItemId, JsonElement Detail)> CreateRequestAsync(
        S9TestHost host, HttpClient client, string csrf, Guid propertyTypeId, Guid roomTypeId, Guid categoryId)
    {
        var response = await S9Http.SendAsync(client, HttpMethod.Post, "/api/v1/quotations",
            CreateBody(propertyTypeId, roomTypeId, categoryId), csrf);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var json = await S9Http.JsonAsync(response);
        var requestId = json.GetProperty("summary").GetProperty("id").GetGuid();
        var itemId = json.GetProperty("rooms")[0].GetProperty("items")[0].GetProperty("id").GetGuid();
        return (requestId, itemId, json);
    }

    public static async Task SubmitAsync(
        HttpClient client, string csrf, Guid requestId, params Guid[] companyIds)
    {
        var response = await S9Http.SendAsync(client, HttpMethod.Post, $"/api/v1/quotations/{requestId}/submit",
            new { companyIds }, csrf);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    public static async Task<(Guid OfferId, string? Etag, JsonElement Detail)> CreateOfferAsync(
        HttpClient vendorClient, string csrf, Guid requestId, Guid itemId, decimal unitPrice, DateTimeOffset validUntil)
    {
        var response = await S9Http.SendAsync(vendorClient, HttpMethod.Post, "/api/v1/vendor/quotation-offers",
            new
            {
                quotationRequestId = requestId,
                items = new[] { new { quotationItemId = itemId, unitPrice, quantity = 1 } },
                validUntil,
                deliveryDays = 3,
                installationIncluded = true,
                notesAr = "شروط",
                notesEn = "terms",
                submit = true,
            }, csrf);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var json = await S9Http.JsonAsync(response);
        return (json.GetProperty("id").GetGuid(), S9Http.Etag(response), json);
    }
}
