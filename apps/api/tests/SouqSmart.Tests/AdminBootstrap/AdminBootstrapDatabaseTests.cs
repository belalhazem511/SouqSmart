using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Features.Authentication;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.AdminBootstrap;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Infrastructure.Security;

namespace SouqSmart.Tests.AdminBootstrap;

/// <summary>
/// Real PostgreSQL proofs for the one-time first-Admin bootstrap tool. Every test gets a fresh
/// database migrated from zero, and every assertion reads the stored state back with a fresh
/// DbContext (never the response or the entity the tool wrote).
/// </summary>
[Trait("Category", "Database")]
public sealed class AdminBootstrapDatabaseTests(AdminBootstrapTemplate template) : IClassFixture<AdminBootstrapTemplate>
{
    private const string StrongPassword = "Sentinel-Passw0rd-77e1";

    private readonly AdminBootstrapTemplate _template = template;

    private static string NewEmail() => $"bootstrap-sentinel-{Guid.NewGuid():N}@example.test";

    private static string LocalPart(string email) => email.Split('@')[0];

    private static async Task<int> RunCliAsync(
        AdminBootstrapTestDatabase database,
        string email,
        string password,
        bool interactive = false,
        string? confirmation1 = null,
        string? confirmation2 = null,
        List<string>? cleared = null,
        StringBuilder? output = null)
    {
        var environment = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [AdminBootstrapCli.EmailVariable] = email,
            [AdminBootstrapCli.PasswordVariable] = password,
            [DatabaseConnection.MigrationsVariable] = database.ConnectionString,
        };

        var console = new CapturingConsole();
        console.IsInteractive = interactive;
        if (interactive)
        {
            console.HiddenPasswords.Enqueue(confirmation1 ?? password);
            console.HiddenPasswords.Enqueue(confirmation2 ?? password);
        }

        var clearedList = cleared ?? [];

        var exit = await AdminBootstrapCli.RunAsync(
            [],
            console,
            name => environment.TryGetValue(name, out var value) ? value : null,
            name =>
            {
                clearedList.Add(name);
                environment.Remove(name);
            },
            bootstrap: null,
            CancellationToken.None);

        output?.Append(console.Output);
        return exit;
    }

    [Fact]
    public async Task First_run_creates_one_verified_admin_through_the_domain_with_clean_audit_and_output()
    {
        await using var database = await AdminBootstrapTestDatabase.CreateAsync(_template);
        var email = NewEmail();
        var local = LocalPart(email);
        var output = new StringBuilder();
        var cleared = new List<string>();

        var exit = await RunCliAsync(database, email, StrongPassword, cleared: cleared, output: output);

        exit.Should().Be(AdminBootstrapCli.ExitSuccess);
        cleared.Should().Contain(AdminBootstrapCli.PasswordVariable);
        output.ToString().Trim().Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().ContainSingle();
        output.ToString().Should().Contain("Admin created");

        await using var db = database.CreateContext();
        var user = await db.UserAccounts.AsNoTracking().SingleAsync();

        user.Email.Should().Be(email.ToLowerInvariant());
        user.EmailVerifiedAt.Should().NotBeNull("the operator controls the mailbox");
        user.TwoFactorEnabled.Should().BeFalse("no 2FA secret is created or enabled by the tool");
        user.TwoFactorSecretEncrypted.Should().BeNull();
        user.TwoFactorLastUsedStep.Should().BeNull();
        user.IsActive.Should().BeTrue();
        user.PasswordHash.Should().NotBeNull().And.NotBe(StrongPassword);
        new Pbkdf2PasswordHasher().Verify(user.PasswordHash!, StrongPassword)
            .Should().BeTrue("the stored hash is produced by the real application hasher");

        var links = await db.UserRoles.AsNoTracking().ToArrayAsync();
        links.Should().ContainSingle("the new account holds the Admin role only");
        links[0].UserId.Should().Be(user.Id);
        links[0].RoleId.Should().Be(RolesSeed.IdFor(RoleCodes.Admin));

        var audits = await db.AuditLogs.AsNoTracking().ToArrayAsync();
        var audit = audits.Should().ContainSingle().Subject;
        audit.Action.Should().Be(AdminBootstrapAudit.Action);
        audit.ActorUserId.Should().BeNull("the system actor is not a user row");
        audit.ActorRole.Should().Be(AdminBootstrapAudit.ActorRole);
        audit.EntityType.Should().Be(nameof(UserAccount));
        audit.EntityId.Should().Be(user.Id.ToString());
        audit.CreatedAt.Should().Be(user.CreatedAt, "the database clock decides both timestamps");
        audit.Data.Should().Contain("emailVerified").And.Contain("operator-mailbox");

        var databaseNow = await db.Database
            .SqlQueryRaw<DateTimeOffset>("SELECT now() AS \"Value\"")
            .SingleAsync();
        (databaseNow - audit.CreatedAt).Should().BeLessThan(TimeSpan.FromMinutes(2),
            "the audit timestamp comes from the database clock");

        // Sentinel scan over every audit field and the whole tool output.
        foreach (var row in audits)
        {
            var blob = string.Join('\n', row.ActorRole, row.Action, row.EntityType, row.EntityId, row.Data, row.IpHash, row.UserAgent);
            blob.Should().NotContain(local, "the email local part must never be audited");
            blob.Should().NotContain(email, "the email must never be audited");
            blob.Should().NotContain(StrongPassword, "the password must never be audited");
        }

        output.ToString().Should().NotContain(local);
        output.ToString().Should().NotContain(email);
        output.ToString().Should().NotContain(StrongPassword);
    }

    [Fact]
    public async Task Second_run_refuses_and_changes_nothing()
    {
        await using var database = await AdminBootstrapTestDatabase.CreateAsync(_template);
        var firstEmail = NewEmail();
        (await RunCliAsync(database, firstEmail, StrongPassword)).Should().Be(AdminBootstrapCli.ExitSuccess);

        await using (var before = database.CreateContext())
        {
            (await before.UserAccounts.CountAsync()).Should().Be(1);
            (await before.UserRoles.CountAsync()).Should().Be(1);
            (await before.AuditLogs.CountAsync()).Should().Be(1);
        }

        var secondEmail = NewEmail();
        var output = new StringBuilder();
        var exit = await RunCliAsync(database, secondEmail, StrongPassword, output: output);

        exit.Should().Be(AdminBootstrapCli.ExitRefused);
        output.ToString().Should().Contain("an Admin account already exists");
        output.ToString().Should().NotContain(secondEmail).And.NotContain(LocalPart(secondEmail)).And.NotContain(StrongPassword);

        await using var after = database.CreateContext();
        var users = await after.UserAccounts.AsNoTracking().ToArrayAsync();
        users.Should().ContainSingle("the second run adds nothing");
        users[0].Email.Should().Be(firstEmail.ToLowerInvariant());
        (await after.UserRoles.AsNoTracking().CountAsync()).Should().Be(1);
        (await after.AuditLogs.AsNoTracking().CountAsync()).Should().Be(1);
        (await after.UserAccounts.AsNoTracking().CountAsync(u => u.Email == secondEmail.ToLowerInvariant())).Should().Be(0);
    }

    [Fact]
    public async Task Existing_email_refuses_without_granting_admin_or_resetting_the_password()
    {
        await using var database = await AdminBootstrapTestDatabase.CreateAsync(_template);
        var email = NewEmail();

        await using (var seed = database.CreateContext())
        {
            var now = DateTimeOffset.UtcNow;
            var existing = UserAccount.Register(email, new Pbkdf2PasswordHasher().Hash("Existing-Pass-1234"),
                "Existing", "Person", AccountType.Individual, "en", now);
            existing.MarkEmailVerified(now);
            seed.UserAccounts.Add(existing);
            seed.UserRoles.Add(UserRole.Assign(existing.Id, RolesSeed.IdFor(RoleCodes.Customer), now));
            await seed.SaveChangesAsync();
        }

        string? preexistingHash;
        await using (var before = database.CreateContext())
        {
            preexistingHash = (await before.UserAccounts.AsNoTracking().SingleAsync()).PasswordHash;
        }

        var output = new StringBuilder();
        var exit = await RunCliAsync(database, email, StrongPassword, output: output);

        exit.Should().Be(AdminBootstrapCli.ExitRefused);
        output.ToString().Should().Contain("an account with that email already exists");
        output.ToString().Should().NotContain(email).And.NotContain(LocalPart(email)).And.NotContain(StrongPassword);

        await using var after = database.CreateContext();
        var user = await after.UserAccounts.AsNoTracking().SingleAsync();
        user.PasswordHash.Should().Be(preexistingHash, "the tool never resets an existing password");
        var links = await after.UserRoles.AsNoTracking().ToArrayAsync();
        links.Should().ContainSingle();
        links[0].RoleId.Should().Be(RolesSeed.IdFor(RoleCodes.Customer), "Admin was not granted to the existing account");
        (await after.AuditLogs.AsNoTracking().CountAsync()).Should().Be(0, "a refusal writes no audit row");
    }

    [Fact]
    public async Task Weak_password_refuses_and_writes_no_rows()
    {
        await using var database = await AdminBootstrapTestDatabase.CreateAsync(_template);
        var output = new StringBuilder();
        const string weak = "weakpw1";

        var exit = await RunCliAsync(database, NewEmail(), weak, output: output);

        exit.Should().Be(AdminBootstrapCli.ExitValidation);
        output.ToString().Should().Contain("at least 8 characters");
        output.ToString().Should().NotContain(weak);

        await using var db = database.CreateContext();
        (await db.UserAccounts.CountAsync()).Should().Be(0);
        (await db.UserRoles.CountAsync()).Should().Be(0);
        (await db.AuditLogs.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Mismatched_confirmation_refuses_and_writes_no_rows()
    {
        await using var database = await AdminBootstrapTestDatabase.CreateAsync(_template);
        const string first = "First-Sentinel-Pass-31";
        const string second = "Second-Sentinel-Pass-32";
        var output = new StringBuilder();

        var exit = await RunCliAsync(database, NewEmail(), first, interactive: true,
            confirmation1: first, confirmation2: second, output: output);

        exit.Should().Be(AdminBootstrapCli.ExitValidation);
        output.ToString().Should().Contain("do not match");
        output.ToString().Should().NotContain(first).And.NotContain(second);

        await using var db = database.CreateContext();
        (await db.UserAccounts.CountAsync()).Should().Be(0);
        (await db.UserRoles.CountAsync()).Should().Be(0);
        (await db.AuditLogs.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Eight_simultaneous_store_calls_create_exactly_one_admin()
    {
        await using var database = await AdminBootstrapTestDatabase.CreateAsync(_template);
        var passwordHash = new Pbkdf2PasswordHasher().Hash(StrongPassword);
        var emails = Enumerable.Range(0, 8).Select(_ => NewEmail()).ToArray();

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, emails.Length).Select(async index =>
        {
            await gate.Task;
            await using var db = database.CreateContext();
            var store = new AdminBootstrapStore(db);
            return await store.TryCreateFirstAdminAsync(emails[index].ToLowerInvariant(), passwordHash, CancellationToken.None);
        }).ToArray();

        gate.SetResult();
        var results = await Task.WhenAll(tasks);

        results.Count(result => result.Outcome == AdminBootstrapOutcome.Created)
            .Should().Be(1, "the advisory lock serialises concurrent bootstrap attempts");
        results.Count(result => result.Outcome == AdminBootstrapOutcome.RefusedAdminExists)
            .Should().Be(emails.Length - 1);
        results.Should().OnlyContain(result => result.Outcome != AdminBootstrapOutcome.RefusedEmailExists);

        await using var check = database.CreateContext();
        var users = await check.UserAccounts.AsNoTracking().ToArrayAsync();
        users.Should().ContainSingle("exactly one account is stored");
        (await check.UserRoles.AsNoTracking().CountAsync()).Should().Be(1);
        (await check.UserRoles.AsNoTracking().SingleAsync()).RoleId.Should().Be(RolesSeed.IdFor(RoleCodes.Admin));
        (await check.AuditLogs.AsNoTracking().CountAsync(a => a.Action == AdminBootstrapAudit.Action)).Should().Be(1);
    }

    [Fact]
    public async Task Parallel_tool_processes_create_exactly_one_admin_and_losers_exit_with_the_refusal_code()
    {
        await using var database = await AdminBootstrapTestDatabase.CreateAsync(_template);
        var emails = Enumerable.Range(0, 8).Select(_ => NewEmail()).ToArray();
        var passwords = Enumerable.Range(0, emails.Length).Select(index => $"Process-Sentinel-Pass-{index:D2}-{Guid.NewGuid():N}").ToArray();

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, emails.Length).Select(async index =>
        {
            await gate.Task;
            return await AdminBootstrapToolProcess.RunAsync(database.ConnectionString, emails[index], passwords[index]);
        }).ToArray();

        gate.SetResult();
        var results = await Task.WhenAll(tasks);

        results.Count(result => result.ExitCode == AdminBootstrapCli.ExitSuccess)
            .Should().Be(1, "only the first tool process creates the Admin");
        results.Count(result => result.ExitCode == AdminBootstrapCli.ExitRefused)
            .Should().Be(emails.Length - 1, "the losers exit with the refusal code");
        results.Should().OnlyContain(result => result.ExitCode == 0 || result.ExitCode == 2,
            "no unexpected error or validation failure");

        foreach (var result in results)
        {
            var output = result.StandardOutput + result.StandardError;
            foreach (var email in emails)
            {
                output.Should().NotContain(email).And.NotContain(LocalPart(email));
            }

            foreach (var password in passwords)
            {
                output.Should().NotContain(password);
            }
        }

        await using var check = database.CreateContext();
        var users = await check.UserAccounts.AsNoTracking().ToArrayAsync();
        users.Should().ContainSingle();
        emails.Select(email => email.ToLowerInvariant()).Should().Contain(users[0].Email);
        (await check.UserRoles.AsNoTracking().CountAsync()).Should().Be(1);
        (await check.AuditLogs.AsNoTracking().CountAsync(a => a.Action == AdminBootstrapAudit.Action)).Should().Be(1);
    }

    private sealed class CapturingConsole : IAdminBootstrapConsole
    {
        public bool IsInteractive { get; set; }

        public Queue<string> HiddenPasswords { get; } = new();

        private readonly StringBuilder _output = new();

        public string Output => _output.ToString();

        public void Write(string text) => _output.Append(text);

        public void WriteLine(string text) => _output.AppendLine(text);

        public string? ReadLine() => null;

        public string ReadHiddenPassword(string prompt)
        {
            _output.Append(prompt);
            return HiddenPasswords.Count > 0 ? HiddenPasswords.Dequeue() : string.Empty;
        }
    }
}
