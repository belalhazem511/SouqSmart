using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>
/// PostgreSQL implementation of the consultation port. Duplicate-open detection is serialized by
/// an advisory lock on `(customer, topic)`, and expiry is a conditional update on `Requested`
/// plus the age condition, so concurrent sweeps cannot expire a scheduled request.
/// </summary>
public sealed class ConsultationStore(SouqSmartDbContext db) : IConsultationStore
{
    public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken) => BeginAsync(cancellationToken);

    public async Task<DateTimeOffset> GetTransactionNowAsync(CancellationToken cancellationToken) =>
        await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT now() AS \"Value\"").SingleAsync(cancellationToken);

    private async Task<ITransactionScope> BeginAsync(CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        return new ConsultationTransactionScope(transaction);
    }

    private sealed class ConsultationTransactionScope(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction)
        : ITransactionScope
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessRuleException(ErrorCodes.ConcurrencyConflict);
        }
    }

    public void ClearChanges() => db.ChangeTracker.Clear();

    public Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken)
    {
        db.AuditLogs.Add(audit);
        return Task.CompletedTask;
    }

    public Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken)
    {
        db.Notifications.Add(notification);
        return Task.CompletedTask;
    }

    public async Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken)
    {
        if (sequence != "consultation_request_numbers")
        {
            throw new ArgumentOutOfRangeException(nameof(sequence), sequence, "unknown sequence");
        }

        return await db.Database
            .SqlQuery<long>($"SELECT nextval('consultation_request_numbers') AS \"Value\"")
            .SingleAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ListAdminUserIdsAsync(CancellationToken cancellationToken) =>
        await (
            from userRole in db.UserRoles.AsNoTracking()
            join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            join user in db.UserAccounts.AsNoTracking() on userRole.UserId equals user.Id
            where (role.Code == RoleCodes.Admin || role.Code == RoleCodes.SuperAdmin) && user.IsActive
            select userRole.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

    public Task<UserAccount?> FindUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db.UserAccounts.AsNoTracking().FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);

    public Task<BusinessProfile?> FindBusinessProfileAsync(Guid userId, CancellationToken cancellationToken) =>
        (from customer in db.CustomerProfiles.AsNoTracking()
         join business in db.BusinessProfiles.AsNoTracking() on customer.Id equals business.CustomerProfileId
         where customer.UserId == userId
         select business).FirstOrDefaultAsync(cancellationToken);

    public async Task AcquireDuplicateLockAsync(
        Guid customerUserId,
        ConsultationTopic topic,
        CancellationToken cancellationToken)
    {
        var key = $"consultation:{customerUserId}:{topic}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
            cancellationToken);
    }

    public Task<ConsultationRequest?> FindOpenDuplicateAsync(
        Guid customerUserId,
        ConsultationTopic topic,
        DateTimeOffset createdSince,
        CancellationToken cancellationToken) =>
        db.ConsultationRequests
            .Where(row => row.CustomerUserId == customerUserId
                          && row.Topic == topic
                          && row.Status == ConsultationRequestStatus.Requested
                          && row.CreatedAt >= createdSince)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task AddRequestAsync(ConsultationRequest request, CancellationToken cancellationToken)
    {
        db.ConsultationRequests.Add(request);
        return Task.CompletedTask;
    }

    public Task<ConsultationRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken) =>
        db.ConsultationRequests.FirstOrDefaultAsync(row => row.Id == id, cancellationToken);

    public Task<ConsultationRequest?> FindOwnedRequestAsync(
        Guid customerUserId,
        Guid id,
        CancellationToken cancellationToken) =>
        db.ConsultationRequests.FirstOrDefaultAsync(
            row => row.Id == id && row.CustomerUserId == customerUserId, cancellationToken);

    public Task<ConsultationRequest?> LockRequestAsync(Guid id, CancellationToken cancellationToken) =>
        db.ConsultationRequests
            .FromSqlInterpolated($"SELECT * FROM consultation_requests WHERE id = {id} FOR UPDATE")
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<(IReadOnlyList<ConsultationRequest> Items, int TotalCount)> ListCustomerRequestsAsync(
        Guid customerUserId,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.ConsultationRequests.AsNoTracking()
            .Where(row => row.CustomerUserId == customerUserId);

        if (statuses.Count > 0)
        {
            var parsed = statuses.Select(ParseStatus).ToArray();
            query = query.Where(row => parsed.Contains(row.Status));
        }

        if (createdFrom is { } from) query = query.Where(row => row.CreatedAt >= from);
        if (createdTo is { } to) query = query.Where(row => row.CreatedAt <= to);

        var total = await query.CountAsync(cancellationToken);
        var ordered = ApplySort(query, sort);
        var rows = await ordered
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (rows, total);
    }

    public async Task<IReadOnlyList<ConsultationRequest>> ListDueForExpiryAsync(
        DateTimeOffset cutoff,
        int batchSize,
        CancellationToken cancellationToken) =>
        await db.ConsultationRequests.AsNoTracking()
            .Where(row => row.Status == ConsultationRequestStatus.Requested && row.CreatedAt < cutoff)
            .OrderBy(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

    public async Task<bool> TryExpireRequestAsync(
        Guid requestId,
        DateTimeOffset cutoff,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var affected = await db.ConsultationRequests
            .Where(row => row.Id == requestId
                          && row.Status == ConsultationRequestStatus.Requested
                          && row.CreatedAt < cutoff)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.Status, ConsultationRequestStatus.Expired)
                    .SetProperty(row => row.UpdatedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public async Task<IReadOnlyList<AuditLog>> ListAuditAsync(
        string entityType,
        Guid entityId,
        int take,
        CancellationToken cancellationToken)
    {
        var id = entityId.ToString();
        return await db.AuditLogs.AsNoTracking()
            .Where(row => row.EntityType == entityType && row.EntityId == id)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    private static IOrderedQueryable<ConsultationRequest> ApplySort(
        IQueryable<ConsultationRequest> query,
        string sort)
    {
        var descending = sort.StartsWith("-", StringComparison.Ordinal);
        var field = descending ? sort[1..] : sort;

        return field switch
        {
            "scheduledAt" => descending
                ? query.OrderByDescending(row => row.ScheduledAt).ThenByDescending(row => row.Id)
                : query.OrderBy(row => row.ScheduledAt).ThenBy(row => row.Id),
            "status" => descending
                ? query.OrderByDescending(row => row.Status).ThenByDescending(row => row.Id)
                : query.OrderBy(row => row.Status).ThenBy(row => row.Id),
            _ => descending
                ? query.OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
                : query.OrderBy(row => row.CreatedAt).ThenBy(row => row.Id),
        };
    }

    private static ConsultationRequestStatus ParseStatus(string value) =>
        Enum.TryParse<ConsultationRequestStatus>(value, true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw new BusinessRuleException(ErrorCodes.InvalidFilter);
}
