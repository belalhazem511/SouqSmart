using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S7;

namespace SouqSmart.Tests.S10;

/// <summary>
/// In-memory consultation port for the HTTP and handler tests. Duplicate serialization and the
/// conditional expiry race are proven on PostgreSQL, not here.
/// </summary>
public sealed class InMemoryConsultationStore(InMemoryIdentityStore identity, TimeProvider clock) : IConsultationStore
{
    private readonly object gate = new();
    private readonly Dictionary<string, long> sequences = [];

    public List<ConsultationRequest> Requests { get; } = [];

    public List<AuditLog> Audits { get; } = [];

    public List<Notification> Notifications { get; } = [];

    public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken) =>
        Task.FromResult<ITransactionScope>(new InMemoryTransactionScope());

    public Task<DateTimeOffset> GetTransactionNowAsync(CancellationToken cancellationToken) =>
        Task.FromResult(clock.GetUtcNow());

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void ClearChanges() { }

    public Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken)
    {
        Audits.Add(audit);
        return Task.CompletedTask;
    }

    public Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken)
    {
        Notifications.Add(notification);
        return Task.CompletedTask;
    }

    public Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            sequences[sequence] = sequences.GetValueOrDefault(sequence) + 1;
            return Task.FromResult(sequences[sequence]);
        }
    }

    public Task<IReadOnlyList<Guid>> ListAdminUserIdsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Guid>>(identity.Users
            .Where(user => user.IsActive)
            .Where(user =>
            {
                var roles = identity.GetRoleCodesAsync(user.Id, cancellationToken).GetAwaiter().GetResult();
                return roles.Contains(RoleCodes.Admin) || roles.Contains(RoleCodes.SuperAdmin);
            })
            .Select(user => user.Id)
            .ToArray());

    public Task<UserAccount?> FindUserAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(identity.Users.FirstOrDefault(user => user.Id == userId));

    public Task<BusinessProfile?> FindBusinessProfileAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult<BusinessProfile?>(null);

    public Task AcquireDuplicateLockAsync(
        Guid customerUserId,
        ConsultationTopic topic,
        CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<ConsultationRequest?> FindOpenDuplicateAsync(
        Guid customerUserId,
        ConsultationTopic topic,
        DateTimeOffset createdSince,
        CancellationToken cancellationToken) =>
        Task.FromResult(Requests
            .Where(row => row.CustomerUserId == customerUserId
                          && row.Topic == topic
                          && row.Status == ConsultationRequestStatus.Requested
                          && row.CreatedAt >= createdSince)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .FirstOrDefault());

    public Task AddRequestAsync(ConsultationRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Task.CompletedTask;
    }

    public Task<ConsultationRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Requests.FirstOrDefault(row => row.Id == id));

    public Task<ConsultationRequest?> FindOwnedRequestAsync(
        Guid customerUserId,
        Guid id,
        CancellationToken cancellationToken) =>
        Task.FromResult(Requests.FirstOrDefault(row => row.Id == id && row.CustomerUserId == customerUserId));

    public Task<ConsultationRequest?> LockRequestAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Requests.FirstOrDefault(row => row.Id == id));

    public Task<(IReadOnlyList<ConsultationRequest> Items, int TotalCount)> ListCustomerRequestsAsync(
        Guid customerUserId,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = Requests.Where(row => row.CustomerUserId == customerUserId);
        if (statuses.Count > 0)
        {
            var parsed = statuses.Select(status => Enum.Parse<ConsultationRequestStatus>(status, true)).ToHashSet();
            query = query.Where(row => parsed.Contains(row.Status));
        }

        if (createdFrom is { } from) query = query.Where(row => row.CreatedAt >= from);
        if (createdTo is { } to) query = query.Where(row => row.CreatedAt <= to);

        var descending = sort.StartsWith('-');
        var field = descending ? sort[1..] : sort;
        var ordered = (field switch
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
        }).ToArray();

        var page = ordered.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToArray();
        return Task.FromResult<(IReadOnlyList<ConsultationRequest>, int)>((page, ordered.Length));
    }

    public Task<IReadOnlyList<ConsultationRequest>> ListDueForExpiryAsync(
        DateTimeOffset cutoff,
        int batchSize,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ConsultationRequest>>(Requests
            .Where(row => row.Status == ConsultationRequestStatus.Requested && row.CreatedAt < cutoff)
            .OrderBy(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .Take(batchSize)
            .ToArray());

    public Task<bool> TryExpireRequestAsync(
        Guid requestId,
        DateTimeOffset cutoff,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        lock (gate)
        {
            var row = Requests.FirstOrDefault(candidate =>
                candidate.Id == requestId
                && candidate.Status == ConsultationRequestStatus.Requested
                && candidate.CreatedAt < cutoff);
            if (row is null) return Task.FromResult(false);
            return Task.FromResult(row.Expire(now));
        }
    }

    public Task<IReadOnlyList<AuditLog>> ListAuditAsync(
        string entityType,
        Guid entityId,
        int take,
        CancellationToken cancellationToken)
    {
        var id = entityId.ToString();
        return Task.FromResult<IReadOnlyList<AuditLog>>(Audits
            .Where(row => row.EntityType == entityType && row.EntityId == id)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Take(take)
            .ToArray());
    }
}
