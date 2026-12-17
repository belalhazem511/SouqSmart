using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Security;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;

namespace SouqSmart.Tests.S9;

/// <summary>
/// HTTP access matrix for all 17 S9 routes: 401 unauthenticated, 403 wrong role, 404 for another
/// customer's request, 404 for an unassigned vendor, 404 for a vendor reading another vendor's
/// offer, admin permission + 2FA, and vendor-scoped offer reads (INV-50, INV-55).
/// </summary>
public sealed class S9RouteAccessTests
{
    private sealed record Fixture(
        S9TestHost Host,
        HttpClient CustomerA,
        string CsrfA,
        HttpClient CustomerB,
        string CsrfB,
        HttpClient VendorA,
        string CsrfA2,
        HttpClient VendorB,
        string CsrfB2,
        HttpClient VendorC,
        string CsrfC,
        HttpClient Admin,
        string AdminCsrf,
        HttpClient AdminNo2Fa,
        string AdminNo2FaCsrf,
        Guid RequestId,
        Guid ItemId,
        Guid OfferA,
        Guid OfferB,
        Guid CompanyA,
        Guid CompanyB,
        Guid CompanyC);

    private static async Task<Fixture> BuildAsync()
    {
        var host = new S9TestHost();
        var (propertyType, roomType, category) = S9Support.SeedReferenceData(host);
        var (customerA, csrfA) = await S9Support.CustomerAsync(host, "s9.access.a@example.com");
        var (customerB, csrfB) = await S9Support.CustomerAsync(host, "s9.access.b@example.com");
        var (vendorA, csrfA2) = await S9Support.VendorAsync(host, "s9.access.va@example.com", "Access Alpha");
        var (vendorB, csrfB2) = await S9Support.VendorAsync(host, "s9.access.vb@example.com", "Access Beta");
        var (vendorC, csrfC) = await S9Support.VendorAsync(host, "s9.access.vc@example.com", "Access Gamma");
        var companyA = host.Companies.Companies.Single(company => company.DisplayNameEn == "Access Alpha").Id;
        var companyB = host.Companies.Companies.Single(company => company.DisplayNameEn == "Access Beta").Id;
        var companyC = host.Companies.Companies.Single(company => company.DisplayNameEn == "Access Gamma").Id;

        var (requestId, itemId, _) = await S9Support.CreateRequestAsync(host, customerA, csrfA, propertyType.Id, roomType.Id, category.Id);
        await S9Support.SubmitAsync(customerA, csrfA, requestId, companyA, companyB);
        var validUntil = host.Clock.UtcNow.AddDays(5);
        var (offerA, _, _) = await S9Support.CreateOfferAsync(vendorA, csrfA2, requestId, itemId, 120m, validUntil);
        var (offerB, _, _) = await S9Support.CreateOfferAsync(vendorB, csrfB2, requestId, itemId, 110m, validUntil);

        var (admin, adminCsrf) = await CompanyTestSupport.SignInAdminAsync(host, "s9.access.admin@example.com");
        var (adminNo2Fa, adminNo2FaCsrf) = await CompanyTestSupport.SignInAsync(host, "s9.access.admin2@example.com", RoleCodes.Admin);
        var adminNo2FaUser = host.Identity.Users.Single(user => user.Email == "s9.access.admin2@example.com");
        foreach (var session in host.Identity.Sessions.Where(session => session.UserId == adminNo2FaUser.Id))
        {
            session.SwitchActiveRole(Session.TwoFactorSetupRole, host.Clock.UtcNow);
        }

        return new Fixture(host, customerA, csrfA, customerB, csrfB, vendorA, csrfA2, vendorB, csrfB2, vendorC, csrfC,
            admin, adminCsrf, adminNo2Fa, adminNo2FaCsrf, requestId, itemId, offerA, offerB, companyA, companyB, companyC);
    }

    [Fact]
    public async Task Every_protected_route_answers_401_without_a_session()
    {
        var f = await BuildAsync();
        using var anonymous = f.Host.CreateClient();
        var routes = new (HttpMethod Method, string Url, object? Body)[]
        {
            (HttpMethod.Get, "/api/v1/quotations", null),
            (HttpMethod.Post, "/api/v1/quotations", new { }),
            (HttpMethod.Get, $"/api/v1/quotations/{f.RequestId}", null),
            (HttpMethod.Patch, $"/api/v1/quotations/{f.RequestId}", new { }),
            (HttpMethod.Post, $"/api/v1/quotations/{f.RequestId}/submit", new { }),
            (HttpMethod.Post, $"/api/v1/quotations/{f.RequestId}/cancel", new { }),
            (HttpMethod.Get, $"/api/v1/quotations/{f.RequestId}/offers", null),
            (HttpMethod.Post, $"/api/v1/quotations/{f.RequestId}/compare", new { }),
            (HttpMethod.Post, $"/api/v1/quotations/{f.RequestId}/accept-offer", new { }),
            (HttpMethod.Get, $"/api/v1/quotation-offers/{f.OfferA}/pdf", null),
            (HttpMethod.Get, "/api/v1/vendor/quotation-requests", null),
            (HttpMethod.Get, $"/api/v1/vendor/quotation-requests/{f.RequestId}", null),
            (HttpMethod.Post, "/api/v1/vendor/quotation-offers", new { }),
            (HttpMethod.Patch, $"/api/v1/vendor/quotation-offers/{f.OfferA}", new { }),
            (HttpMethod.Post, $"/api/v1/admin/quotations/{f.RequestId}/assign", new { }),
        };

        foreach (var (method, url, body) in routes)
        {
            var response = await S9Http.SendAsync(anonymous, method, url, body);
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, $"{method} {url} must require a session");
        }
    }

    [Fact]
    public async Task Wrong_roles_get_403_and_foreign_rows_get_404()
    {
        var f = await BuildAsync();
        var validUntil = f.Host.Clock.UtcNow.AddDays(5);

        // Customer calling vendor routes and the admin route: 403.
        foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, "/api/v1/vendor/quotation-requests", null),
            (HttpMethod.Get, $"/api/v1/vendor/quotation-requests/{f.RequestId}", null),
            (HttpMethod.Post, "/api/v1/vendor/quotation-offers", new { quotationRequestId = f.RequestId }),
            (HttpMethod.Patch, $"/api/v1/vendor/quotation-offers/{f.OfferA}", new { }),
            (HttpMethod.Post, $"/api/v1/admin/quotations/{f.RequestId}/assign", new { companyIds = new[] { f.CompanyC } }),
        })
        {
            var response = await S9Http.SendAsync(f.CustomerA, method, url, body, f.CsrfA);
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"customer {method} {url}");
        }

        // A vendor account also holds the customer permissions, so the customer routes scope it to
        // its own rows (200 list, 404 on another customer's request) instead of leaking R1; the
        // admin route stays 403.
        var vendorOwnList = await f.VendorA.GetAsync("/api/v1/quotations");
        vendorOwnList.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.JsonAsync(vendorOwnList)).GetProperty("totalCount").GetInt32().Should().Be(0);
        foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, $"/api/v1/quotations/{f.RequestId}", null),
            (HttpMethod.Patch, $"/api/v1/quotations/{f.RequestId}", new { }),
            (HttpMethod.Post, $"/api/v1/quotations/{f.RequestId}/submit", new { }),
            (HttpMethod.Post, $"/api/v1/quotations/{f.RequestId}/cancel", new { }),
            (HttpMethod.Post, $"/api/v1/quotations/{f.RequestId}/compare", new { }),
            (HttpMethod.Post, $"/api/v1/quotations/{f.RequestId}/accept-offer",
                new { offerId = f.OfferA, offerVersion = 1, acceptTerms = true }),
        })
        {
            var response = await S9Http.SendAsync(f.VendorA, method, url, body, f.CsrfA2, ifMatch: "W/\"0\"", idempotencyKey: "vendor-accept");
            response.StatusCode.Should().Be(HttpStatusCode.NotFound, $"vendor on another customer's row {method} {url}");
        }

        var vendorAdmin = await S9Http.SendAsync(f.VendorA, HttpMethod.Post, $"/api/v1/admin/quotations/{f.RequestId}/assign",
            new { companyIds = new[] { f.CompanyC } }, f.CsrfA2);
        vendorAdmin.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Another customer: every own-request route answers 404 (never 403 — no existence leak).
        foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, $"/api/v1/quotations/{f.RequestId}", null),
            (HttpMethod.Patch, $"/api/v1/quotations/{f.RequestId}", new { description = "x" }),
            (HttpMethod.Post, $"/api/v1/quotations/{f.RequestId}/submit", new { }),
            (HttpMethod.Post, $"/api/v1/quotations/{f.RequestId}/cancel", new { }),
            (HttpMethod.Get, $"/api/v1/quotations/{f.RequestId}/offers", null),
            (HttpMethod.Post, $"/api/v1/quotations/{f.RequestId}/compare", new { }),
            (HttpMethod.Post, $"/api/v1/quotations/{f.RequestId}/accept-offer",
                new { offerId = f.OfferA, offerVersion = 1, acceptTerms = true }),
            (HttpMethod.Get, $"/api/v1/quotation-offers/{f.OfferA}/pdf", null),
        })
        {
            var response = await S9Http.SendAsync(f.CustomerB, method, url, body, f.CsrfB, ifMatch: "W/\"0\"", idempotencyKey: "foreign-key");
            response.StatusCode.Should().Be(HttpStatusCode.NotFound, $"foreign customer {method} {url}");
        }

        // Vendor C is not assigned: 404 on the request, the offer and the PDF link.
        foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, $"/api/v1/vendor/quotation-requests/{f.RequestId}", null),
            (HttpMethod.Post, "/api/v1/vendor/quotation-offers",
                new { quotationRequestId = f.RequestId, items = new[] { new { quotationItemId = f.ItemId, unitPrice = 50m, quantity = 1 } }, validUntil }),
            (HttpMethod.Patch, $"/api/v1/vendor/quotation-offers/{f.OfferA}", new { withdraw = true }),
            (HttpMethod.Get, $"/api/v1/quotation-offers/{f.OfferA}/pdf", null),
        })
        {
            var response = await S9Http.SendAsync(f.VendorC, method, url, body, f.CsrfC, ifMatch: "W/\"0\"");
            response.StatusCode.Should().Be(HttpStatusCode.NotFound, $"unassigned vendor {method} {url}");
        }

        // Vendor B cannot read or change vendor A's offer.
        var crossVendorPdf = await f.VendorB.GetAsync($"/api/v1/quotation-offers/{f.OfferA}/pdf");
        crossVendorPdf.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var crossVendorPatch = await S9Http.SendAsync(f.VendorB, HttpMethod.Patch, $"/api/v1/vendor/quotation-offers/{f.OfferA}",
            new { withdraw = true }, f.CsrfB2, ifMatch: "W/\"0\"");
        crossVendorPatch.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Vendor A's scoped offer list returns only its own row (INV-55).
        var scoped = await f.VendorA.GetAsync($"/api/v1/quotations/{f.RequestId}/offers");
        scoped.StatusCode.Should().Be(HttpStatusCode.OK);
        var scopedJson = await S9Http.JsonAsync(scoped);
        scopedJson.GetProperty("totalCount").GetInt32().Should().Be(1);
        (await S9Http.TextAsync(scoped)).Should().NotContain(f.OfferB.ToString());

        // Admin without 2FA (setup-only session) is refused; admin with 2FA is allowed. A fresh
        // Open request is used because R1 is already OffersReceived and assignment is Submitted/Open only.
        var propertyType = f.Host.Quotations.PropertyTypes.First();
        var roomType = f.Host.Quotations.RoomTypes.First();
        var category = f.Host.Catalog.Categories.First();
        var (secondRequestId, _, _) = await S9Support.CreateRequestAsync(
            f.Host, f.CustomerA, f.CsrfA, propertyType.Id, roomType.Id, category.Id);
        await S9Support.SubmitAsync(f.CustomerA, f.CsrfA, secondRequestId, f.CompanyA);
        var no2fa = await S9Http.SendAsync(f.AdminNo2Fa, HttpMethod.Post, $"/api/v1/admin/quotations/{secondRequestId}/assign",
            new { companyIds = new[] { f.CompanyC } }, f.AdminNo2FaCsrf);
        no2fa.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var with2fa = await S9Http.SendAsync(f.Admin, HttpMethod.Post, $"/api/v1/admin/quotations/{secondRequestId}/assign",
            new { companyIds = new[] { f.CompanyC } }, f.AdminCsrf);
        with2fa.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
