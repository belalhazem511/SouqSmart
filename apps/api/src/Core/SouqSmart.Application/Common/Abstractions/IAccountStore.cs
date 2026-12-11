using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>
/// Persistence port for customer-owned data: addresses and in-app notifications.
/// </summary>
public interface IAccountStore
{
    Task<IReadOnlyList<Address>> ListAddressesAsync(Guid customerProfileId, CancellationToken cancellationToken);

    Task<Address?> FindAddressAsync(Guid customerProfileId, Guid addressId, CancellationToken cancellationToken);

    Task AddAddressAsync(Address address, CancellationToken cancellationToken);

    /// <summary>Unsets the default flag on every other address of the owner (partial unique index guard).</summary>
    Task ClearOtherDefaultsAsync(Guid customerProfileId, DateTimeOffset now, CancellationToken cancellationToken);

    void RemoveAddress(Address address);

    Task<(IReadOnlyList<Notification> Items, int TotalCount)> ListNotificationsAsync(
        Guid userId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);

    Task<int> CountUnreadNotificationsAsync(Guid userId, CancellationToken cancellationToken);

    Task<Notification?> FindNotificationAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken);

    void AddAudit(AuditLog entry);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
