using System.Net;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S9;

namespace SouqSmart.Tests.S10;

internal sealed record InstallationSeed(
    Guid OrderId,
    Guid VendorOrderId,
    Guid ItemAId,
    Guid ItemBId,
    Guid CompanyId,
    Guid CustomerProfileId);

internal sealed record ProviderSeed(
    Guid ProviderId,
    Guid UserId,
    HttpClient Client,
    string Csrf);

internal static class S10Support
{
    public static async Task<(HttpClient Client, string Csrf, Guid UserId, Guid ProfileId)> CustomerAsync(
        S10TestHost host,
        string email)
    {
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, email);
        var user = host.Identity.Users.Single(candidate => candidate.Email == email);
        var profile = host.Identity.Profiles.FirstOrDefault(candidate => candidate.UserId == user.Id);
        if (profile is null)
        {
            profile = CustomerProfile.Create(user.Id, "عميل تجريبي", "Test Customer", host.Clock.UtcNow);
            host.Identity.Profiles.Add(profile);
        }
        return (client, csrf, user.Id, profile.Id);
    }

    public static async Task<(HttpClient Client, string Csrf, Guid UserId)> AdminAsync(S10TestHost host, string email)
    {
        var (client, csrf) = await CompanyTestSupport.SignInAdminAsync(host, email);
        var user = host.Identity.Users.Single(candidate => candidate.Email == email);
        return (client, csrf, user.Id);
    }

    public static async Task<ProviderSeed> ProviderAsync(
        S10TestHost host,
        string email,
        string nameEn,
        string governorate = "Cairo",
        string city = "Cairo",
        bool approved = true,
        string? coverageGovernorates = null,
        Guid? companyId = null)
    {
        var (client, csrf) = await CompanyTestSupport.SignInAsync(host, email, RoleCodes.ServiceProvider);
        var user = host.Identity.Users.Single(candidate => candidate.Email == email);
        var provider = SouqSmart.Domain.Entities.ServiceProvider.Create(
            "مزود تركيب",
            nameEn,
            companyId is null ? ServiceProviderType.Independent : ServiceProviderType.Company,
            companyId,
            email,
            "+201111111111",
            coverageGovernorates ?? $"[\"{governorate}\"]",
            host.Clock.UtcNow,
            user.Id,
            verified: approved,
            status: approved ? ServiceProviderStatus.Approved : ServiceProviderStatus.Pending);
        host.Installations.Providers.Add(provider);
        return new ProviderSeed(provider.Id, user.Id, client, csrf);
    }

    public static void SeedArea(
        S10TestHost host,
        Guid companyId,
        string governorate = "Cairo",
        string city = "Cairo",
        ServiceKind kind = ServiceKind.Installation)
    {
        host.Companies.Areas.Add(ServiceArea.Create(
            companyId, kind, governorate, city, "Test district", host.Clock.UtcNow));
    }

    public static InstallationSeed SeedDeliveredOrder(
        S10TestHost host,
        Guid customerUserId,
        Guid customerProfileId,
        Guid companyId,
        string productNameEn = "Installed appliance",
        bool delivered = true)
    {
        var now = host.Clock.UtcNow;
        var order = Order.Create(
            $"SS-{Guid.NewGuid():N}"[..14],
            customerUserId,
            customerProfileId,
            "EGP",
            200m,
            0m,
            0m,
            10m,
            210m,
            null,
            null,
            "{}",
            null,
            null,
            null,
            now);
        var vendorOrder = VendorOrder.Create(
            order.Id,
            companyId,
            $"VO-{Guid.NewGuid():N}"[..14],
            "EGP",
            200m,
            0m,
            0m,
            10m,
            0m,
            200m,
            210m,
            now);
        vendorOrder.SetStatus(delivered ? VendorOrderStatus.Delivered : VendorOrderStatus.Shipped, now);

        var itemA = OrderItem.Create(
            order.Id,
            vendorOrder.Id,
            null,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "منتج تركيب",
            productNameEn,
            "نسخة افتراضية",
            "Default variant",
            $"SKU-A-{Guid.NewGuid():N}"[..20],
            "{}",
            100m,
            1,
            0m,
            null,
            0m,
            null,
            0m,
            100m,
            "EGP");
        var itemB = OrderItem.Create(
            order.Id,
            vendorOrder.Id,
            null,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "منتج تركيب ثان",
            $"{productNameEn} 2",
            "نسخة افتراضية",
            "Default variant",
            $"SKU-B-{Guid.NewGuid():N}"[..20],
            "{}",
            100m,
            1,
            0m,
            null,
            0m,
            null,
            0m,
            100m,
            "EGP");

        host.Orders.Orders.Add(order);
        host.Orders.VendorOrders.Add(vendorOrder);
        host.Orders.Items.Add(itemA);
        host.Orders.Items.Add(itemB);

        return new InstallationSeed(order.Id, vendorOrder.Id, itemA.Id, itemB.Id, companyId, customerProfileId);
    }

    public static object Window(DateOnly date, int fromHour = 9, int toHour = 11) => new
    {
        date,
        from = new TimeOnly(fromHour, 0),
        to = new TimeOnly(toHour, 0),
    };

    public static DateOnly WorkingDate(S10TestHost host) =>
        DateOnly.FromDateTime(host.Clock.UtcNow.AddDays(2).UtcDateTime);

    public static object CreateInstallationBody(
        InstallationSeed seed,
        DateOnly date,
        Guid[]? itemIds = null,
        string city = "Cairo",
        string governorate = "Cairo",
        object? window = null) => new
        {
            orderId = seed.OrderId,
            orderItemIds = itemIds ?? [seed.ItemAId],
            address = new
            {
                label = "Home",
                recipientName = "Test Customer",
                phone = "+201234567890",
                governorate,
                city,
                streetLine1 = "1 Test Street",
            },
            preferredWindows = new[] { window ?? Window(date) },
            contact = new { name = "Test Customer", phone = "+201234567890" },
            notes = "Ring the bell",
            accessNotes = "Gate code 12",
        };

    public static async Task<(HttpResponseMessage Response, Guid RequestId, Guid AppointmentId)> CreateInstallationAsync(
        S10TestHost host,
        HttpClient customer,
        string csrf,
        InstallationSeed seed,
        DateOnly? date = null,
        Guid[]? itemIds = null)
    {
        var response = await S9Http.SendAsync(
            customer,
            HttpMethod.Post,
            "/api/v1/installations",
            CreateInstallationBody(seed, date ?? WorkingDate(host), itemIds),
            csrf);
        if (response.StatusCode is not (HttpStatusCode.Created or HttpStatusCode.OK))
        {
            return (response, Guid.Empty, Guid.Empty);
        }

        var json = await S9Http.JsonAsync(response);
        var requestId = json.GetProperty("id").GetGuid();
        var appointmentId = json.GetProperty("appointments").GetArrayLength() > 0
            ? json.GetProperty("appointments")[0].GetProperty("id").GetGuid()
            : Guid.Empty;
        return (response, requestId, appointmentId);
    }

    public static async Task<HttpResponseMessage> AssignAsync(
        HttpClient admin,
        string csrf,
        Guid requestId,
        Guid providerId,
        DateTimeOffset? start = null,
        DateTimeOffset? end = null) =>
        await S9Http.SendAsync(
            admin,
            HttpMethod.Post,
            $"/api/v1/admin/installations/{requestId}/assign",
            new { serviceProviderId = providerId, scheduledStart = start, scheduledEnd = end },
            csrf);

    public static object CreateConsultationBody(
        string topic = "Design",
        string channel = "Phone",
        string description = "Please advise on the living room design.") => new
        {
            topic,
            description,
            preferredChannel = channel,
            preferredSlots = new[]
            {
                new { date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), from = new TimeOnly(10, 0), to = new TimeOnly(11, 0) },
            },
            contact = new { name = "Test Customer", phone = "+201234567890" },
        };

    public static async Task<(HttpResponseMessage Response, string? Id, string? Reference)> CreateConsultationAsync(
        HttpClient customer,
        string csrf,
        object body)
    {
        var response = await S9Http.SendAsync(customer, HttpMethod.Post, "/api/v1/consultations", body, csrf);
        if (response.StatusCode != HttpStatusCode.Created) return (response, null, null);
        var json = await S9Http.JsonAsync(response);
        return (response, json.GetProperty("id").GetString(), json.GetProperty("reference").GetString());
    }
}
