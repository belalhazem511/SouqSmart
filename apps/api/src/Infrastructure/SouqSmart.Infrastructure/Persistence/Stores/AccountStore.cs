using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>EF Core implementation of the customer-data port (addresses, notifications).</summary>
public sealed class AccountStore(SouqSmartDbContext db) : IAccountStore
{
    public async Task<IReadOnlyList<Address>> ListAddressesAsync(
        Guid customerProfileId,
        CancellationToken cancellationToken) =>
        await db.Addresses
            .Where(address => address.CustomerProfileId == customerProfileId && address.ArchivedAt == null)
            .OrderByDescending(address => address.IsDefaultShipping)
            .ThenByDescending(address => address.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<Address?> FindAddressAsync(Guid customerProfileId, Guid addressId, CancellationToken cancellationToken) =>
        db.Addresses.FirstOrDefaultAsync(
            address => address.Id == addressId
                       && address.CustomerProfileId == customerProfileId
                       && address.ArchivedAt == null,
            cancellationToken);

    public Task AddAddressAsync(Address address, CancellationToken cancellationToken)
    {
        db.Addresses.Add(address);
        return Task.CompletedTask;
    }

    public Task ClearOtherDefaultsAsync(
        Guid customerProfileId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        db.Addresses
            .Where(address => address.CustomerProfileId == customerProfileId && address.IsDefaultShipping)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(address => address.IsDefaultShipping, false)
                    .SetProperty(address => address.UpdatedAt, now),
                cancellationToken);

    public void RemoveAddress(Address address) => db.Addresses.Remove(address);

    public async Task<(IReadOnlyList<Notification> Items, int TotalCount)> ListNotificationsAsync(
        Guid userId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.Notifications.Where(notification => notification.UserId == userId);

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(notification => notification.CreatedAt)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task<int> CountUnreadNotificationsAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Notifications.CountAsync(notification => notification.UserId == userId && !notification.IsRead, cancellationToken);

    public Task<Notification?> FindNotificationAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken) =>
        db.Notifications.FirstOrDefaultAsync(
            notification => notification.Id == notificationId && notification.UserId == userId,
            cancellationToken);

    public void AddAudit(AuditLog entry) => db.AuditLogs.Add(entry);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
