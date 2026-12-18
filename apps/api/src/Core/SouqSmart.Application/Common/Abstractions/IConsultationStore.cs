using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Common.Abstractions;

public interface IConsultationStore
{
    Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken);
    Task<DateTimeOffset> GetTransactionNowAsync(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    void ClearChanges();
    Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken);
    Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken);
    Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> ListAdminUserIdsAsync(CancellationToken cancellationToken);

    Task<UserAccount?> FindUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<BusinessProfile?> FindBusinessProfileAsync(Guid userId, CancellationToken cancellationToken);

    Task AcquireDuplicateLockAsync(Guid customerUserId, ConsultationTopic topic, CancellationToken cancellationToken);
    Task<ConsultationRequest?> FindOpenDuplicateAsync(
        Guid customerUserId,
        ConsultationTopic topic,
        DateTimeOffset createdSince,
        CancellationToken cancellationToken);

    Task AddRequestAsync(ConsultationRequest request, CancellationToken cancellationToken);
    Task<ConsultationRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken);
    Task<ConsultationRequest?> FindOwnedRequestAsync(Guid customerUserId, Guid id, CancellationToken cancellationToken);
    Task<ConsultationRequest?> LockRequestAsync(Guid id, CancellationToken cancellationToken);

    Task<(IReadOnlyList<ConsultationRequest> Items, int TotalCount)> ListCustomerRequestsAsync(
        Guid customerUserId,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ConsultationRequest>> ListDueForExpiryAsync(
        DateTimeOffset cutoff,
        int batchSize,
        CancellationToken cancellationToken);

    Task<bool> TryExpireRequestAsync(
        Guid requestId,
        DateTimeOffset cutoff,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AuditLog>> ListAuditAsync(string entityType, Guid entityId, int take, CancellationToken cancellationToken);
}
