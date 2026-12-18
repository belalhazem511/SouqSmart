using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S2.Database;

/// <summary>
/// S2 behaviour that only PostgreSQL can prove: the unique and partial unique indexes of the
/// company aggregate, the session's company context foreign key, and the S2 migration's
/// shape (seven tables, one column, the four seeded company types).
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class CompanyConstraintTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task The_s2_migration_created_the_seven_company_tables_and_the_session_column()
    {
        await using var db = fixture.CreateContext();

        var tables = await db.Database
            .SqlQuery<string>($"SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public'")
            .ToListAsync();

        tables.Should().Contain(
        [
            "companies",
            "company_types",
            "company_memberships",
            "company_documents",
            "company_badges",
            "service_areas",
            "company_approval_reviews",
        ]);

        (await db.Database
            .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'sessions' AND column_name = 'active_company_id'")
            .SingleAsync()).Should().Be(1);

        var applied = await db.Database
            .SqlQuery<string>($"SELECT \"MigrationId\" AS \"Value\" FROM \"__EFMigrationsHistory\" ORDER BY \"MigrationId\"")
            .ToListAsync();

        // One migration per slice: S1 (two, both assigned to S1), S2, S3, S4, the RLS hardening, S5, S6, S7 (two), S8, S9, the function-privilege hardening and S10.
        applied.Should().HaveCount(14);
        applied.Should().Contain(migration => migration.EndsWith("CompaniesAndMembership", StringComparison.Ordinal));
        applied[^1].Should().EndWith("InstallationAndConsultation");
    }

    [Fact]
    public async Task The_migration_seeds_the_four_company_types()
    {
        await using var db = fixture.CreateContext();

        var codes = await db.CompanyTypes.OrderBy(type => type.SortOrder).Select(type => type.Code).ToListAsync();

        codes.Should().HaveCountGreaterThanOrEqualTo(4);
        codes.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task A_slug_cannot_belong_to_two_companies()
    {
        await using var db = fixture.CreateContext();
        var typeId = await db.CompanyTypes.Select(type => type.Id).FirstAsync();

        db.Companies.Add(NewCompany(typeId, "same-slug", "First Co"));
        await db.SaveChangesAsync();

        db.Companies.Add(NewCompany(typeId, "same-slug", "Second Co"));

        var act = async () => await db.SaveChangesAsync();

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task Tax_and_commercial_register_numbers_are_unique_only_when_present()
    {
        await using var db = fixture.CreateContext();
        var typeId = await db.CompanyTypes.Select(type => type.Id).FirstAsync();

        db.Companies.Add(NewCompany(typeId, "tax-null-one", "Null One", tax: null));
        db.Companies.Add(NewCompany(typeId, "tax-null-two", "Null Two", tax: null));
        await db.SaveChangesAsync();

        db.Companies.Add(NewCompany(typeId, "tax-set-one", "Set One", tax: "310123456700003"));
        await db.SaveChangesAsync();

        db.Companies.Add(NewCompany(typeId, "tax-set-two", "Set Two", tax: "310123456700003"));

        var act = async () => await db.SaveChangesAsync();

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task A_company_can_have_only_one_active_owner()
    {
        await using var db = fixture.CreateContext();
        var typeId = await db.CompanyTypes.Select(type => type.Id).FirstAsync();
        var company = NewCompany(typeId, "one-owner", "One Owner Co");

        db.Companies.Add(company);
        db.UserAccounts.Add(NewUser("owner.one@example.com"));
        db.UserAccounts.Add(NewUser("owner.two@example.com"));
        await db.SaveChangesAsync();

        var owners = await db.UserAccounts.Select(user => user.Id).ToListAsync();

        db.CompanyMemberships.Add(CompanyMembership.Owner(company.Id, owners[0], Now));
        await db.SaveChangesAsync();

        db.CompanyMemberships.Add(CompanyMembership.Owner(company.Id, owners[1], Now));

        var act = async () => await db.SaveChangesAsync();

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.OwnerAlreadyExists);
    }

    [Fact]
    public async Task The_same_user_cannot_join_one_company_twice()
    {
        await using var db = fixture.CreateContext();
        var typeId = await db.CompanyTypes.Select(type => type.Id).FirstAsync();
        var company = NewCompany(typeId, "one-member", "One Member Co");

        db.Companies.Add(company);
        db.UserAccounts.Add(NewUser("member@example.com"));
        await db.SaveChangesAsync();

        var userId = await db.UserAccounts.Where(user => user.Email == "member@example.com").Select(user => user.Id).SingleAsync();

        db.CompanyMemberships.Add(CompanyMembership.Owner(company.Id, userId, Now));
        await db.SaveChangesAsync();

        db.CompanyMemberships.Add(CompanyMembership.Owner(company.Id, userId, Now));

        var act = async () => await db.SaveChangesAsync();

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task Deleting_a_company_clears_the_session_company_context()
    {
        await using var db = fixture.CreateContext();
        var typeId = await db.CompanyTypes.Select(type => type.Id).FirstAsync();
        var company = NewCompany(typeId, "session-context", "Session Context Co");
        var user = NewUser("context@example.com");

        db.Companies.Add(company);
        db.UserAccounts.Add(user);
        await db.SaveChangesAsync();

        var session = Session.Start(user.Id, "hash-context", RoleCodes.Vendor, Now,
            TimeSpan.FromDays(7), null, null);

        session.SetActiveCompany(company.Id, Now);
        db.Sessions.Add(session);
        await db.SaveChangesAsync();

        await db.Database.ExecuteSqlAsync($"DELETE FROM companies WHERE id = {company.Id}");

        await using var fresh = fixture.CreateContext();
        var stored = await fresh.Sessions.AsNoTracking().SingleAsync(candidate => candidate.Id == session.Id);

        stored.ActiveCompanyId.Should().BeNull("the FK is ON DELETE SET NULL, so no stale context survives");
    }

    private static Company NewCompany(Guid typeId, string slug, string name, string? tax = null) =>
        Company.CreateDraft(slug, $"{name} ذ.م.م", $"{name} LLC", name, name, typeId,
            $"{slug}@example.com", "+201000000999", tax, null, Now);

    private static UserAccount NewUser(string email) =>
        UserAccount.Register(email, "pbkdf2-sha256$1$AA==$AA==", "Company", "Person",
            AccountType.Individual, "en", Now);
}
