using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// Read-back for the account routes (S11 part 5, gap group (a)): profile, addresses, role switch and
/// deactivation. Every state change is read back with a fresh DbContext; every refused request is
/// checked to leave the rows unchanged.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class AccountPersistenceTests(S11RealPostgresHost host)
{
    private readonly S11RealPostgresHost _host = host;

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode expected, string because)
    {
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, "{0}: {1}", because, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static object AddressBody(string label, string line1, bool? setAsDefault) => new
    {
        label,
        recipientName = "Nora Ali",
        phone = "+201234567890",
        governorate = "Cairo",
        city = "Cairo",
        line1,
        district = (string?)null,
        line2 = (string?)null,
        building = (string?)null,
        floor = (string?)null,
        apartment = (string?)null,
        postalCode = (string?)null,
        setAsDefault,
    };

    [Fact]
    public async Task Profile_patch_is_stored_and_an_invalid_patch_changes_nothing()
    {
        var customer = await _host.ActorAsync([RoleCodes.Customer]);

        var patched = await S11Http.SendAsync(customer.Client, HttpMethod.Patch, "/api/v1/account/profile", new
        {
            displayName = "Nora Ali",
            firstName = "Nora",
            lastName = "Ali",
            phone = "+201234567890",
            preferredLocale = "en",
            customer = new { fullNameAr = "نورا علي", fullNameEn = "Nora Ali", birthDate = "1995-05-05" },
            business = (object?)null,
        });
        await JsonAsync(patched, HttpStatusCode.OK, "profile patch");

        await using (var db = _host.CreateContext())
        {
            var user = await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == customer.UserId);
            user.FirstName.Should().Be("Nora", "the response must equal the stored row");
            user.LastName.Should().Be("Ali");
            user.Phone.Should().Be("+201234567890");
            user.PreferredLanguage.Should().Be("en");

            var profile = await db.CustomerProfiles.AsNoTracking().SingleAsync(p => p.UserId == customer.UserId);
            profile.FullNameAr.Should().Be("نورا علي");
            profile.FullNameEn.Should().Be("Nora Ali");
            profile.BirthDate.Should().Be(new DateOnly(1995, 5, 5));
        }

        var invalid = await S11Http.SendAsync(customer.Client, HttpMethod.Patch, "/api/v1/account/profile", new
        {
            displayName = "Changed",
            firstName = "Changed",
            lastName = "Changed",
            phone = (string?)null,
            preferredLocale = "fr",
            customer = (object?)null,
            business = (object?)null,
        });
        invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest, "an unsupported locale is a validation error");

        await using (var db = _host.CreateContext())
        {
            var user = await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == customer.UserId);
            user.FirstName.Should().Be("Nora", "a refused patch must not change the stored row");
            user.LastName.Should().Be("Ali");
            user.PreferredLanguage.Should().Be("en");
        }
    }

    [Fact]
    public async Task Addresses_create_update_default_archive_and_refusals_are_stored()
    {
        var customer = await _host.ActorAsync([RoleCodes.Customer]);
        var other = await _host.ActorAsync([RoleCodes.Customer]);

        var created = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/account/addresses",
            AddressBody("Home", "1 Main St", setAsDefault: true));
        var firstId = (await JsonAsync(created, HttpStatusCode.Created, "first address")).GetProperty("id").GetGuid();

        var second = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/account/addresses",
            AddressBody("Work", "2 Main St", setAsDefault: true));
        var secondId = (await JsonAsync(second, HttpStatusCode.Created, "second address")).GetProperty("id").GetGuid();

        await using (var db = _host.CreateContext())
        {
            var first = await db.Addresses.AsNoTracking().SingleAsync(a => a.Id == firstId);
            first.Label.Should().Be("Home");
            first.StreetLine1.Should().Be("1 Main St");
            first.IsDefaultShipping.Should().BeFalse("a newer default address replaces the old default in the database");

            var stored = await db.Addresses.AsNoTracking().SingleAsync(a => a.Id == secondId);
            stored.IsDefaultShipping.Should().BeTrue();
            stored.ArchivedAt.Should().BeNull();
        }

        var update = await S11Http.SendAsync(customer.Client, HttpMethod.Patch, $"/api/v1/account/addresses/{firstId}",
            AddressBody("Home 2", "3 Main St", setAsDefault: true));
        await JsonAsync(update, HttpStatusCode.OK, "address update");

        await using (var db = _host.CreateContext())
        {
            var first = await db.Addresses.AsNoTracking().SingleAsync(a => a.Id == firstId);
            first.Label.Should().Be("Home 2");
            first.StreetLine1.Should().Be("3 Main St");
            first.IsDefaultShipping.Should().BeTrue();
            (await db.Addresses.AsNoTracking().SingleAsync(a => a.Id == secondId))
                .IsDefaultShipping.Should().BeFalse("only one default shipping address survives");
        }

        // Negative: another user cannot update or delete an address they do not own.
        var foreignPatch = await S11Http.SendAsync(other.Client, HttpMethod.Patch, $"/api/v1/account/addresses/{firstId}",
            AddressBody("Hijack", "9 Evil St", setAsDefault: true));
        foreignPatch.StatusCode.Should().Be(HttpStatusCode.NotFound, "an address of another user is not visible");

        var foreignDelete = await S11Http.SendAsync(other.Client, HttpMethod.Delete, $"/api/v1/account/addresses/{firstId}");
        foreignDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var missing = await S11Http.SendAsync(customer.Client, HttpMethod.Patch, $"/api/v1/account/addresses/{Guid.NewGuid()}",
            AddressBody("Ghost", "0 Nowhere", setAsDefault: false));
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);

        await using (var db = _host.CreateContext())
        {
            var first = await db.Addresses.AsNoTracking().SingleAsync(a => a.Id == firstId);
            first.Label.Should().Be("Home 2", "a refused patch or delete must not change or archive the row");
            first.StreetLine1.Should().Be("3 Main St");
            first.ArchivedAt.Should().BeNull();
        }

        var delete = await S11Http.SendAsync(customer.Client, HttpMethod.Delete, $"/api/v1/account/addresses/{firstId}");
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent, await delete.Content.ReadAsStringAsync());

        await using (var db = _host.CreateContext())
        {
            var first = await db.Addresses.AsNoTracking().SingleAsync(a => a.Id == firstId);
            first.ArchivedAt.Should().NotBeNull("delete is a soft archive, the row stays for old orders");
            first.IsDefaultShipping.Should().BeFalse("an archived address is not the default any more");
        }

        var list = await customer.Client.GetAsync("/api/v1/account/addresses");
        var listBody = await JsonAsync(list, HttpStatusCode.OK, "address list");
        var ids = listBody.EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToArray();
        ids.Should().NotContain(firstId, "an archived address is not listed");
        ids.Should().Contain(secondId);
    }

    [Fact]
    public async Task Switch_role_stores_the_active_role_and_company_and_refuses_a_non_member()
    {
        var user = await _host.ActorAsync([RoleCodes.Customer, RoleCodes.Vendor]);
        var otherOwner = await _host.ActorAsync([RoleCodes.Customer]);
        var now = DateTimeOffset.UtcNow;
        Guid companyId;
        Guid foreignCompanyId;
        await using (var db = _host.CreateContext())
        {
            var tag = Guid.NewGuid().ToString("N")[..10];
            var type = CompanyType.Create(Guid.NewGuid(), $"sw-type-{tag}", "بائع", "Seller");
            db.CompanyTypes.Add(type);
            var own = Company.CreateDraft($"sw-co-{tag}", "بائع", $"Seller {tag}", "بائع", $"Seller {tag}",
                type.Id, $"sw-co-{tag}@example.com", "+201000000001", null, null, now);
            var foreign = Company.CreateDraft($"sw-fo-{tag}", "بائع", $"Foreign {tag}", "بائع", $"Foreign {tag}",
                type.Id, $"sw-fo-{tag}@example.com", "+201000000002", null, null, now);
            db.Companies.AddRange(own, foreign);
            await db.SaveChangesAsync();
            companyId = own.Id;
            foreignCompanyId = foreign.Id;
            db.CompanyMemberships.Add(CompanyMembership.Owner(companyId, user.UserId, now));
            db.CompanyMemberships.Add(CompanyMembership.Owner(foreignCompanyId, otherOwner.UserId, now));
            await db.SaveChangesAsync();
        }

        var refused = await S11Http.SendAsync(user.Client, HttpMethod.Post, "/api/v1/account/switch-role",
            new { role = "Vendor", companyId = foreignCompanyId });
        refused.StatusCode.Should().BeOneOf(new[] { HttpStatusCode.BadRequest, HttpStatusCode.Forbidden, HttpStatusCode.NotFound }, "a company the user is not a member of cannot be activated: " + await refused.Content.ReadAsStringAsync());

        await using (var db = _host.CreateContext())
        {
            var session = await db.Sessions.AsNoTracking().Where(s => s.UserId == user.UserId).OrderByDescending(s => s.CreatedAt).FirstAsync();
            session.ActiveRole.Should().Be(RoleCodes.Customer, "a refused switch must not change the session");
            session.ActiveCompanyId.Should().BeNull();
        }

        var switched = await S11Http.SendAsync(user.Client, HttpMethod.Post, "/api/v1/account/switch-role",
            new { role = "Vendor", companyId });
        await JsonAsync(switched, HttpStatusCode.OK, "switch to the vendor role of the own company");

        await using (var db = _host.CreateContext())
        {
            var session = await db.Sessions.AsNoTracking().Where(s => s.UserId == user.UserId).OrderByDescending(s => s.CreatedAt).FirstAsync();
            session.ActiveRole.Should().Be(RoleCodes.Vendor, "the switch is persisted on the session row");
            session.ActiveCompanyId.Should().Be(companyId);
        }

        var back = await S11Http.SendAsync(user.Client, HttpMethod.Post, "/api/v1/account/switch-role",
            new { role = "Customer", companyId = (Guid?)null });
        await JsonAsync(back, HttpStatusCode.OK, "switch back to customer");

        await using (var db = _host.CreateContext())
        {
            var session = await db.Sessions.AsNoTracking().Where(s => s.UserId == user.UserId).OrderByDescending(s => s.CreatedAt).FirstAsync();
            session.ActiveRole.Should().Be(RoleCodes.Customer);
            session.ActiveCompanyId.Should().BeNull();
        }
    }

    [Fact]
    public async Task Deactivate_marks_the_account_and_revokes_the_sessions_in_postgresql()
    {
        var customer = await _host.ActorAsync([RoleCodes.Customer]);

        var response = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/account/deactivate",
            new { reason = "Leaving" });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());

        await using (var db = _host.CreateContext())
        {
            var user = await db.UserAccounts.AsNoTracking().SingleAsync(u => u.Id == customer.UserId);
            user.DeactivatedAt.Should().NotBeNull("the account row carries the deactivation time");

            var sessions = await db.Sessions.AsNoTracking().Where(s => s.UserId == customer.UserId).ToArrayAsync();
            sessions.Should().NotBeEmpty();
            sessions.Should().OnlyContain(s => s.RevokedAt != null, "every session of the account is revoked in the database");
        }

        var after = await customer.Client.GetAsync("/api/v1/account/profile");
        after.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "the revoked session no longer authenticates");
    }
}
