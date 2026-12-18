using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Common.Abstractions;

public interface IInstallationStore
{
    Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken);
    Task<DateTimeOffset> GetTransactionNowAsync(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken);
    Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken);
    Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> ListAdminUserIdsAsync(CancellationToken cancellationToken);

    Task<Order?> FindOrderAsync(Guid orderId, CancellationToken cancellationToken);
    Task<IReadOnlyList<OrderItem>> ListOrderItemsAsync(IReadOnlyCollection<Guid> orderItemIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<VendorOrder>> ListVendorOrdersAsync(Guid orderId, CancellationToken cancellationToken);
    Task<Guid?> FindCustomerProfileIdAsync(Guid customerUserId, CancellationToken cancellationToken);
    Task<Address?> FindOwnedAddressAsync(Guid customerUserId, Guid addressId, CancellationToken cancellationToken);

    Task<ServiceProvider?> FindProviderAsync(Guid providerId, CancellationToken cancellationToken);
    Task<ServiceProvider?> FindProviderByUserIdAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ServiceProvider>> ListCoveringProvidersAsync(string governorate, string city, CancellationToken cancellationToken);
    Task<bool> AreaHasInstallationServiceAsync(string governorate, string city, CancellationToken cancellationToken);
    Task<IReadOnlyList<ServiceProvider>> ListProvidersByIdsAsync(IReadOnlyCollection<Guid> providerIds, CancellationToken cancellationToken);

    Task AddRequestAsync(InstallationRequest request, CancellationToken cancellationToken);
    Task<InstallationRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken);
    Task<InstallationRequest?> FindOwnedRequestAsync(Guid customerUserId, Guid id, CancellationToken cancellationToken);
    Task<InstallationRequest?> FindOpenByItemSetAsync(Guid customerUserId, string openItemSetKey, CancellationToken cancellationToken);
    Task<InstallationRequest?> LockRequestAsync(Guid id, CancellationToken cancellationToken);
    Task AcquireItemSetLockAsync(Guid customerUserId, string openItemSetKey, CancellationToken cancellationToken);

    Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> ListCustomerRequestsAsync(
        Guid customerUserId,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> ListAdminRequestsAsync(
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> ListProviderRequestsAsync(
        Guid providerId,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);

    Task AddAppointmentAsync(InstallationAppointment appointment, CancellationToken cancellationToken);
    Task AcquireProviderScheduleLockAsync(Guid providerId, CancellationToken cancellationToken);
    Task<InstallationAppointment?> FindAppointmentAsync(Guid appointmentId, CancellationToken cancellationToken);
    Task<IReadOnlyList<InstallationAppointment>> ListAppointmentsAsync(Guid requestId, CancellationToken cancellationToken);
    Task<InstallationAppointment?> FindLatestAppointmentAsync(Guid requestId, CancellationToken cancellationToken);
    Task<int> CountOverlappingAppointmentsAsync(
        Guid providerId,
        DateTimeOffset start,
        DateTimeOffset end,
        Guid? excludeAppointmentId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AuditLog>> ListAuditAsync(string entityType, Guid entityId, int take, CancellationToken cancellationToken);
}
