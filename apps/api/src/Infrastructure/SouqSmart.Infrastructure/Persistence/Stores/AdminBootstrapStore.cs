using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Features.Authentication;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>
/// Persistence for the one-time operator bootstrap. The advisory lock is transaction-scoped, so
/// two tool processes started together serialise: only the first can see "no admin" and insert.
/// The same transaction also re-checks the guards, so a loser changes nothing.
/// </summary>
public sealed class AdminBootstrapStore(SouqSmartDbContext db) : IAdminBootstrapStore
{
    private const string BootstrapLockKey = "admin.bootstrap";

    public async Task<AdminBootstrapResult> TryCreateFirstAdminAsync(
        string normalizedEmail,
        string passwordHash,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({BootstrapLockKey}, 0))",
            cancellationToken);

        var privilegedRoleIds = new[]
        {
            RolesSeed.IdFor(RoleCodes.Admin),
            RolesSeed.IdFor(RoleCodes.SuperAdmin),
        };

        if (await db.UserRoles.AnyAsync(link => privilegedRoleIds.Contains(link.RoleId), cancellationToken))
        {
            return new AdminBootstrapResult(AdminBootstrapOutcome.RefusedAdminExists, null);
        }

        if (await db.UserAccounts.AnyAsync(user => user.Email == normalizedEmail, cancellationToken))
        {
            return new AdminBootstrapResult(AdminBootstrapOutcome.RefusedEmailExists, null);
        }

        // The database clock decides every timestamp of the row, the role link and the audit entry.
        var now = await db.Database
            .SqlQueryRaw<DateTimeOffset>("SELECT now() AS \"Value\"")
            .SingleAsync(cancellationToken);

        var account = UserAccount.Register(
            normalizedEmail,
            passwordHash,
            "Platform",
            "Administrator",
            AccountType.Individual,
            "en",
            now);

        // The operator controls the mailbox; the reason is recorded in the audit data below.
        account.MarkEmailVerified(now);

        db.UserAccounts.Add(account);
        db.UserRoles.Add(UserRole.Assign(account.Id, RolesSeed.IdFor(RoleCodes.Admin), now));
        db.AuditLogs.Add(AuditLog.Record(
            AdminBootstrapAudit.Action,
            nameof(UserAccount),
            account.Id.ToString(),
            now,
            actorUserId: null,
            actorRole: AdminBootstrapAudit.ActorRole,
            data: AdminBootstrapAudit.Data));

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new AdminBootstrapResult(AdminBootstrapOutcome.Created, account.Id);
    }
}
