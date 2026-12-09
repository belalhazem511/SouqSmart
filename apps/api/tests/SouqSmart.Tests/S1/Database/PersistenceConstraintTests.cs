using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;

namespace SouqSmart.Tests.S1.Database;

/// <summary>
/// Behaviour that only a real PostgreSQL can prove: unique indexes, partial indexes, check
/// constraints, foreign keys, persisted revocation and transaction rollback.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class PersistenceConstraintTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Duplicate_email_is_refused_with_the_documented_code()
    {
        await using var db = fixture.CreateContext();
        var store = new IdentityStore(db);

        await store.AddUserAsync(NewUser("duplicate@example.com"), [RoleCodes.Customer], default);
        await store.SaveChangesAsync(default);

        await store.AddUserAsync(NewUser("duplicate@example.com"), [RoleCodes.Customer], default);

        var act = async () => await store.SaveChangesAsync(default);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.EmailAlreadyRegistered);
    }

    [Fact]
    public async Task Email_is_stored_lowercase_and_the_database_enforces_it()
    {
        await using var db = fixture.CreateContext();
        var store = new IdentityStore(db);

        await store.AddUserAsync(NewUser("Mixed.Case@Example.COM"), [RoleCodes.Customer], default);
        await store.SaveChangesAsync(default);

        (await db.UserAccounts.CountAsync(user => user.Email == "mixed.case@example.com")).Should().Be(1);

        var act = async () => await db.Database.ExecuteSqlRawAsync(
            "UPDATE user_accounts SET email = 'UPPER@example.com' WHERE email = 'mixed.case@example.com'");

        (await act.Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be(ErrorCodesForDatabase.CheckViolation);
    }

    [Fact]
    public async Task Phone_is_unique_when_present_and_may_be_null_for_many_accounts()
    {
        await using var db = fixture.CreateContext();
        var store = new IdentityStore(db);

        await store.AddUserAsync(NewUser("phone.one@example.com", "+201000000010"), [], default);
        await store.AddUserAsync(NewUser("phone.null.one@example.com"), [], default);
        await store.AddUserAsync(NewUser("phone.null.two@example.com"), [], default);
        await store.SaveChangesAsync(default);

        await store.AddUserAsync(NewUser("phone.two@example.com", "+201000000010"), [], default);
        var act = async () => await store.SaveChangesAsync(default);

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.PhoneAlreadyRegistered);
    }

    [Fact]
    public async Task Preferred_language_is_limited_to_ar_and_en_by_the_database()
    {
        await using var db = fixture.CreateContext();
        var store = new IdentityStore(db);

        await store.AddUserAsync(NewUser("language@example.com"), [], default);
        await store.SaveChangesAsync(default);

        var act = async () => await db.Database.ExecuteSqlRawAsync(
            "UPDATE user_accounts SET preferred_language = 'fr' WHERE email = 'language@example.com'");

        (await act.Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be(ErrorCodesForDatabase.CheckViolation);
    }

    [Fact]
    public async Task Session_revocation_is_persisted_and_idempotent()
    {
        await using var db = fixture.CreateContext();
        var store = new IdentityStore(db);

        var user = NewUser("sessions@example.com");
        await store.AddUserAsync(user, [RoleCodes.Customer], default);
        await store.AddSessionAsync(
            Session.Start(user.Id, new string('a', 64), RoleCodes.Customer, Now, TimeSpan.FromDays(7), null, null),
            default);
        await store.AddSessionAsync(
            Session.Start(user.Id, new string('b', 64), RoleCodes.Customer, Now, TimeSpan.FromDays(7), null, null),
            default);
        await store.SaveChangesAsync(default);

        var revoked = await store.RevokeSessionsAsync(user.Id, Session.RevokedByPasswordReset, Now, default);

        revoked.Should().Be(2);

        await using var check = fixture.CreateContext();
        var sessions = await check.Sessions.Where(session => session.UserId == user.Id).ToListAsync();

        sessions.Should().OnlyContain(session =>
            session.RevokedAt != null && session.RevokedReason == Session.RevokedByPasswordReset);
        sessions.Should().OnlyContain(session => !session.IsActive(Now));

        var again = await store.RevokeSessionsAsync(user.Id, Session.RevokedByPasswordReset, Now, default);
        again.Should().Be(0);
    }

    [Fact]
    public async Task Token_supersede_only_touches_pending_rows()
    {
        await using var db = fixture.CreateContext();
        var store = new IdentityStore(db);

        var user = NewUser("tokens@example.com");
        await store.AddUserAsync(user, [], default);
        await store.AddTokenAsync(
            VerificationToken.Issue(user.Id, VerificationPurpose.EmailVerification, "hash-a", Now, TimeSpan.FromHours(1)),
            default);
        await store.SaveChangesAsync(default);

        await store.SupersedeTokensAsync(user.Id, VerificationPurpose.EmailVerification, Now, default);

        await using var check = fixture.CreateContext();
        var tokens = await check.VerificationTokens.Where(token => token.UserId == user.Id).ToListAsync();

        tokens.Should().OnlyContain(token => token.Status == VerificationTokenStatus.Superseded);
        tokens.Should().OnlyContain(token => !token.IsUsable(Now));
    }

    [Fact]
    public async Task Roles_are_seeded_and_role_assignment_is_unique()
    {
        await using var db = fixture.CreateContext();

        var codes = await db.Roles.Select(role => role.Code).ToListAsync();

        codes.Should().BeEquivalentTo(RoleCodes.All);
        codes.Should().Contain(RoleCodes.Staff);

        var user = NewUser("roles@example.com");
        var store = new IdentityStore(db);
        await store.AddUserAsync(user, [RoleCodes.Customer], default);
        await store.SaveChangesAsync(default);

        (await store.GetRoleCodesAsync(user.Id, default)).Should().BeEquivalentTo([RoleCodes.Customer]);

        var roleId = await db.Roles.Where(role => role.Code == RoleCodes.Customer).Select(role => role.Id).SingleAsync();
        var duplicate = UserRole.Assign(user.Id, roleId, Now);
        db.UserRoles.Add(duplicate);

        var act = async () => await db.SaveChangesAsync(default);

        // The unique index on (user_id, role_id) is present; the context maps the violation.
        (await act.Should().ThrowAsync<BusinessRuleException>()).Which.Code.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task Foreign_keys_reject_orphans_and_cascade_from_the_account()
    {
        await using var db = fixture.CreateContext();

        db.Sessions.Add(Session.Start(Guid.CreateVersion7(), new string('c', 64), RoleCodes.Customer, Now,
            TimeSpan.FromDays(1), null, null));

        var act = async () => await db.SaveChangesAsync(default);

        (await act.Should().ThrowAsync<DbUpdateException>()).Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.SqlState.Should().Be(ErrorCodesForDatabase.ForeignKeyViolation);

        await using var second = fixture.CreateContext();
        var store = new IdentityStore(second);
        var user = NewUser("cascade@example.com");
        await store.AddUserAsync(user, [], default);
        await store.AddSessionAsync(
            Session.Start(user.Id, new string('d', 64), RoleCodes.Customer, Now, TimeSpan.FromDays(1), null, null),
            default);
        await second.SaveChangesAsync(default);

        await second.UserAccounts.Where(account => account.Id == user.Id).ExecuteDeleteAsync();

        await using var third = fixture.CreateContext();
        (await third.Sessions.CountAsync(session => session.UserId == user.Id)).Should().Be(0);
    }

    [Fact]
    public async Task Only_one_default_shipping_address_exists_per_owner()
    {
        await using var db = fixture.CreateContext();
        var store = new IdentityStore(db);

        var user = NewUser("addresses@example.com");
        await store.AddUserAsync(user, [], default);
        await store.AddCustomerProfileAsync(CustomerProfile.Create(user.Id, "Owner", null, Now), default);
        await db.SaveChangesAsync(default);

        var profileId = await db.CustomerProfiles.Where(profile => profile.UserId == user.Id).Select(profile => profile.Id).SingleAsync();

        var first = NewAddress(profileId, "Home");
        first.MakeDefaultShipping(Now, true);
        db.Addresses.Add(first);
        await db.SaveChangesAsync(default);

        var second = NewAddress(profileId, "Work");
        second.MakeDefaultShipping(Now, true);
        db.Addresses.Add(second);

        var act = async () => await db.SaveChangesAsync(default);

        (await act.Should().ThrowAsync<BusinessRuleException>()).Which.Code.Should().Be(ErrorCodes.Conflict);

        // The failed insert is not stored, so archiving the default releases the partial index
        // for a new default.
        await using var cleanup = fixture.CreateContext();
        await cleanup.Addresses
            .Where(address => address.Id == first.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(address => address.ArchivedAt, Now));

        await using var retry = fixture.CreateContext();
        var replacement = NewAddress(profileId, "Work");
        replacement.MakeDefaultShipping(Now, true);
        retry.Addresses.Add(replacement);
        await retry.SaveChangesAsync(default);

        (await retry.Addresses.CountAsync(address =>
                address.CustomerProfileId == profileId && address.IsDefaultShipping && address.ArchivedAt == null))
            .Should().Be(1);
    }

    [Fact]
    public async Task A_failed_transaction_leaves_no_rows_behind()
    {
        await using var db = fixture.CreateContext();

        await using var transaction = await db.Database.BeginTransactionAsync();

        var store = new IdentityStore(db);
        await store.AddUserAsync(NewUser("rollback@example.com"), [], default);
        await store.SaveChangesAsync(default);

        (await db.UserAccounts.CountAsync(user => user.Email == "rollback@example.com")).Should().Be(1);

        await transaction.RollbackAsync();

        await using var check = fixture.CreateContext();
        (await check.UserAccounts.CountAsync(user => user.Email == "rollback@example.com")).Should().Be(0);
    }

    [Fact]
    public async Task Migration_creates_the_thirteen_s1_tables_and_records_the_s1_history_rows()
    {
        await using var db = fixture.CreateContext();

        var tables = await db.Database
            .SqlQueryRaw<string>("SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public'")
            .ToListAsync();

        // S1's tables must exist. The set is no longer exhaustive: every later slice adds its
        // own tables to the same database, and each slice's tests prove its own (S2:
        // `S2/Database/CompanyConstraintTests`).
        tables.Should().Contain(
        [
            "addresses", "audit_logs", "business_profiles", "customer_profiles", "file_assets",
            "notifications", "roles", "sessions", "system_settings", "two_factor_recovery_codes",
            "user_accounts", "user_roles", "verification_tokens", "__EFMigrationsHistory",
        ]);

        var history = await db.Database
            .SqlQueryRaw<string>("SELECT \"MigrationId\" AS \"Value\" FROM \"__EFMigrationsHistory\"")
            .ToListAsync();

        history.Should().Contain(migration => migration.EndsWith("_InitialIdentityAndPlatform"));
        history.Should().Contain(migration => migration.EndsWith("_TwoFactorRecoveryCodes"));

        (await db.Roles.CountAsync()).Should().Be(7);
    }

    [Fact]
    public async Task Two_factor_step_is_persisted_so_a_replay_is_refused_after_a_restart()
    {
        await using var db = fixture.CreateContext();
        var store = new IdentityStore(db);

        var user = NewUser("totp.step@example.com");
        await store.AddUserAsync(user, [], default);
        await store.SaveChangesAsync(default);

        user.TryConsumeTwoFactorStep(1_000, Now).Should().BeTrue();
        await store.SaveChangesAsync(default);

        await using var check = fixture.CreateContext();
        var reloaded = await check.UserAccounts.SingleAsync(account => account.Id == user.Id);

        reloaded.TwoFactorLastUsedStep.Should().Be(1_000);
        reloaded.TryConsumeTwoFactorStep(1_000, Now).Should().BeFalse();
        reloaded.TryConsumeTwoFactorStep(1_001, Now).Should().BeTrue();
    }

    [Fact]
    public async Task Only_one_concurrent_caller_consumes_a_recovery_code()
    {
        await using var setup = fixture.CreateContext();
        var store = new IdentityStore(setup);
        var user = NewUser("recovery.race@example.com");
        await store.AddUserAsync(user, [], default);
        await store.ReplaceRecoveryCodesAsync(user.Id, [new string('a', 64)], Now, default);
        await setup.SaveChangesAsync(default);

        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();

        // Two real connections, one conditional UPDATE each: the row decides the winner.
        var results = await Task.WhenAll(
            new IdentityStore(first).TryConsumeRecoveryCodeAsync(user.Id, new string('a', 64), Now, default),
            new IdentityStore(second).TryConsumeRecoveryCodeAsync(user.Id, new string('a', 64), Now, default));

        results.Count(consumed => consumed).Should().Be(1);

        await using var check = fixture.CreateContext();
        (await check.TwoFactorRecoveryCodes.CountAsync(code => code.UserId == user.Id && code.ConsumedAt == null))
            .Should().Be(0);
    }

    [Fact]
    public async Task Replacing_recovery_codes_deletes_the_previous_set()
    {
        await using var db = fixture.CreateContext();
        var store = new IdentityStore(db);
        var user = NewUser("recovery.rotate@example.com");

        await store.AddUserAsync(user, [], default);
        await store.ReplaceRecoveryCodesAsync(user.Id, [new string('b', 64), new string('c', 64)], Now, default);
        await db.SaveChangesAsync(default);

        await store.ReplaceRecoveryCodesAsync(user.Id, [new string('d', 64)], Now, default);
        await db.SaveChangesAsync(default);

        await using var check = fixture.CreateContext();
        var stored = await check.TwoFactorRecoveryCodes.Where(code => code.UserId == user.Id).ToListAsync();

        stored.Should().ContainSingle();
        stored.Single().CodeHash.Should().Be(new string('d', 64));
        (await store.CountUnusedRecoveryCodesAsync(user.Id, default)).Should().Be(1);
    }

    [Fact]
    public async Task Recovery_codes_are_removed_with_the_account()
    {
        await using var db = fixture.CreateContext();
        var store = new IdentityStore(db);
        var user = NewUser("recovery.cascade@example.com");

        await store.AddUserAsync(user, [], default);
        await store.ReplaceRecoveryCodesAsync(user.Id, [new string('e', 64)], Now, default);
        await db.SaveChangesAsync(default);

        await db.UserAccounts.Where(account => account.Id == user.Id).ExecuteDeleteAsync();

        await using var check = fixture.CreateContext();
        (await check.TwoFactorRecoveryCodes.CountAsync(code => code.UserId == user.Id)).Should().Be(0);
    }

    private static UserAccount NewUser(string email, string? phone = null) =>
        UserAccountWithPhone(email, phone);

    private static UserAccount UserAccountWithPhone(string email, string? phone)
    {
        var user = UserAccount.Register(email, "pbkdf2-sha256$1$AA==$AA==", "Test", "Person",
            AccountType.Individual, "en", Now);

        if (phone is not null)
        {
            user.UpdateProfile("Test", "Person", phone, "en", Now);
        }

        return user;
    }

    private static Address NewAddress(Guid customerProfileId, string label) =>
        Address.Create(customerProfileId, label, "Recipient", "+201000000099", "Cairo", "Nasr City",
            "1 Test Street", Now);
}

/// <summary>PostgreSQL SQLSTATE values used by the assertions above.</summary>
internal static class ErrorCodesForDatabase
{
    internal const string UniqueViolation = "23505";
    internal const string ForeignKeyViolation = "23503";
    internal const string CheckViolation = "23514";
}
