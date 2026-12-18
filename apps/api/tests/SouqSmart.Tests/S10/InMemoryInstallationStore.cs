using System.Text.Json;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S7;

namespace SouqSmart.Tests.S10;

/// <summary>
/// In-memory installation port for the HTTP tests. It mirrors the owner scoping and conditional
/// transitions of the EF store; advisory locks, row locks and the partial unique index are proven
/// on PostgreSQL.
/// </summary>
public sealed class InMemoryInstallationStore(
    InMemoryIdentityStore identity,
    InMemoryAccountStore accounts,
    InMemoryOrderStore orders,
    InMemoryCompanyStore companies,
    TimeProvider clock) : IInstallationStore
{
    private static readonly InstallationRequestStatus[] OpenStatuses =
    [
        InstallationRequestStatus.Requested,
        InstallationRequestStatus.Assigned,
        InstallationRequestStatus.Scheduled,
        InstallationRequestStatus.InProgress,
    ];

    private readonly object gate = new();
    private readonly Dictionary<string, long> sequences = [];

    public List<SouqSmart.Domain.Entities.ServiceProvider> Providers { get; } = [];

    public List<InstallationRequest> Requests { get; } = [];

    public List<InstallationAppointment> Appointments { get; } = [];

    public List<AuditLog> Audits { get; } = [];

    public List<Notification> Notifications { get; } = [];

    public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken) =>
        Task.FromResult<ITransactionScope>(new InMemoryTransactionScope());

    public Task<DateTimeOffset> GetTransactionNowAsync(CancellationToken cancellationToken) =>
        Task.FromResult(clock.GetUtcNow());

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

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

    public Task<Order?> FindOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
        Task.FromResult(orders.Orders.FirstOrDefault(order => order.Id == orderId));

    public Task<IReadOnlyList<OrderItem>> ListOrderItemsAsync(
        IReadOnlyCollection<Guid> orderItemIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<OrderItem>>(orders.Items
            .Where(item => orderItemIds.Contains(item.Id))
            .ToArray());

    public Task<IReadOnlyList<VendorOrder>> ListVendorOrdersAsync(Guid orderId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<VendorOrder>>(orders.VendorOrders
            .Where(vendorOrder => vendorOrder.OrderId == orderId)
            .ToArray());

    public Task<Guid?> FindCustomerProfileIdAsync(Guid customerUserId, CancellationToken cancellationToken) =>
        Task.FromResult(identity.Profiles.FirstOrDefault(profile => profile.UserId == customerUserId)?.Id);

    public Task<Address?> FindOwnedAddressAsync(
        Guid customerUserId,
        Guid addressId,
        CancellationToken cancellationToken)
    {
        var profileId = identity.Profiles.FirstOrDefault(profile => profile.UserId == customerUserId)?.Id;
        if (profileId is null) return Task.FromResult<Address?>(null);

        return Task.FromResult(accounts.Addresses.FirstOrDefault(address =>
            address.Id == addressId
            && address.CustomerProfileId == profileId
            && address.ArchivedAt == null));
    }

    public Task<SouqSmart.Domain.Entities.ServiceProvider?> FindProviderAsync(Guid providerId, CancellationToken cancellationToken) =>
        Task.FromResult(Providers.FirstOrDefault(provider => provider.Id == providerId));

    public Task<SouqSmart.Domain.Entities.ServiceProvider?> FindProviderByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Providers.FirstOrDefault(provider => provider.UserId == userId));

    public Task<IReadOnlyList<SouqSmart.Domain.Entities.ServiceProvider>> ListCoveringProvidersAsync(
        string governorate,
        string city,
        CancellationToken cancellationToken)
    {
        var eligible = Providers
            .Where(provider => provider.Status == ServiceProviderStatus.Approved && provider.IsVerified)
            .ToArray();

        return Task.FromResult<IReadOnlyList<SouqSmart.Domain.Entities.ServiceProvider>>(eligible
            .Where(provider => provider.CompanyId is { } companyId
                ? companies.Areas.Any(area =>
                    area.CompanyId == companyId
                    && area.IsActive
                    && area.ServiceKind is ServiceKind.Installation or ServiceKind.Both
                    && area.Governorate == governorate
                    && (area.City == city || area.City == ""))
                : CoversGovernorate(provider.CoverageGovernorates, governorate))
            .OrderByDescending(provider => provider.RatingAverage)
            .ThenBy(provider => provider.NameEn, StringComparer.Ordinal)
            .ToArray());
    }

    public async Task<bool> AreaHasInstallationServiceAsync(
        string governorate,
        string city,
        CancellationToken cancellationToken)
    {
        var hasArea = companies.Areas.Any(area =>
            area.IsActive
            && area.ServiceKind is ServiceKind.Installation or ServiceKind.Both
            && area.Governorate == governorate
            && (area.City == city || area.City == ""));
        if (hasArea) return true;

        var providers = await ListCoveringProvidersAsync(governorate, city, cancellationToken);
        return providers.Count > 0;
    }

    public Task<IReadOnlyList<SouqSmart.Domain.Entities.ServiceProvider>> ListProvidersByIdsAsync(
        IReadOnlyCollection<Guid> providerIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SouqSmart.Domain.Entities.ServiceProvider>>(Providers
            .Where(provider => providerIds.Contains(provider.Id))
            .ToArray());

    public Task AddRequestAsync(InstallationRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Task.CompletedTask;
    }

    public Task<InstallationRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Requests.FirstOrDefault(row => row.Id == id));

    public Task<InstallationRequest?> FindOwnedRequestAsync(
        Guid customerUserId,
        Guid id,
        CancellationToken cancellationToken) =>
        Task.FromResult(Requests.FirstOrDefault(row => row.Id == id && row.CustomerUserId == customerUserId));

    public Task<InstallationRequest?> FindOpenByItemSetAsync(
        Guid customerUserId,
        string openItemSetKey,
        CancellationToken cancellationToken) =>
        Task.FromResult(Requests
            .Where(row => row.CustomerUserId == customerUserId
                          && row.OpenItemSetKey == openItemSetKey
                          && OpenStatuses.Contains(row.Status))
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .FirstOrDefault());

    public Task<InstallationRequest?> LockRequestAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Requests.FirstOrDefault(row => row.Id == id));

    public Task AcquireItemSetLockAsync(Guid customerUserId, string openItemSetKey, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> ListCustomerRequestsAsync(
        Guid customerUserId,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken) =>
        PageAsync(Requests.Where(row => row.CustomerUserId == customerUserId), statuses, createdFrom, createdTo, sort, pageIndex, pageSize);

    public Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> ListAdminRequestsAsync(
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken) =>
        PageAsync(Requests, statuses, createdFrom, createdTo, sort, pageIndex, pageSize);

    public Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> ListProviderRequestsAsync(
        Guid providerId,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken) =>
        PageAsync(Requests.Where(row => row.ServiceProviderId == providerId), statuses, createdFrom, createdTo, sort, pageIndex, pageSize);

    public Task AddAppointmentAsync(InstallationAppointment appointment, CancellationToken cancellationToken)
    {
        Appointments.Add(appointment);
        return Task.CompletedTask;
    }

    public Task AcquireProviderScheduleLockAsync(Guid providerId, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task<InstallationAppointment?> FindAppointmentAsync(Guid appointmentId, CancellationToken cancellationToken) =>
        Task.FromResult(Appointments.FirstOrDefault(row => row.Id == appointmentId));

    public Task<IReadOnlyList<InstallationAppointment>> ListAppointmentsAsync(
        Guid requestId,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<InstallationAppointment>>(Appointments
            .Where(row => row.InstallationRequestId == requestId)
            .OrderBy(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .ToArray());

    public Task<InstallationAppointment?> FindLatestAppointmentAsync(
        Guid requestId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Appointments
            .Where(row => row.InstallationRequestId == requestId)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .FirstOrDefault());

    public Task<int> CountOverlappingAppointmentsAsync(
        Guid providerId,
        DateTimeOffset start,
        DateTimeOffset end,
        Guid? excludeAppointmentId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Appointments.Count(row =>
            row.ServiceProviderId == providerId
            && row.ScheduledStart < end
            && row.ScheduledEnd > start
            && row.Status is not (InstallationAppointmentStatus.Cancelled
                or InstallationAppointmentStatus.Rescheduled
                or InstallationAppointmentStatus.Failed)
            && (excludeAppointmentId == null || row.Id != excludeAppointmentId)));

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

    private Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> PageAsync(
        IEnumerable<InstallationRequest> source,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize)
    {
        var query = source;
        if (statuses.Count > 0)
        {
            var parsed = statuses.Select(status => Enum.Parse<InstallationRequestStatus>(status, true)).ToHashSet();
            query = query.Where(row => parsed.Contains(row.Status));
        }

        if (createdFrom is { } from) query = query.Where(row => row.CreatedAt >= from);
        if (createdTo is { } to) query = query.Where(row => row.CreatedAt <= to);

        var descending = sort.StartsWith('-');
        var field = descending ? sort[1..] : sort;
        var ordered = (field switch
        {
            "appointment.scheduledAt" => descending
                ? query.OrderByDescending(row => FindLatestAppointmentAsync(row.Id, default).Result?.ScheduledStart)
                    .ThenByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
                : query.OrderBy(row => FindLatestAppointmentAsync(row.Id, default).Result?.ScheduledStart)
                    .ThenBy(row => row.CreatedAt).ThenBy(row => row.Id),
            "status" => descending
                ? query.OrderByDescending(row => row.Status).ThenByDescending(row => row.Id)
                : query.OrderBy(row => row.Status).ThenBy(row => row.Id),
            _ => descending
                ? query.OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
                : query.OrderBy(row => row.CreatedAt).ThenBy(row => row.Id),
        }).ToArray();

        var page = ordered.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToArray();
        return Task.FromResult<(IReadOnlyList<InstallationRequest>, int)>((page, ordered.Length));
    }

    private static bool CoversGovernorate(string coverageJson, string governorate)
    {
        if (string.IsNullOrWhiteSpace(coverageJson) || string.IsNullOrWhiteSpace(governorate)) return false;

        try
        {
            using var document = JsonDocument.Parse(coverageJson);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return false;
            foreach (var item in document.RootElement.EnumerateArray())
            {
                var value = item.ValueKind switch
                {
                    JsonValueKind.String => item.GetString(),
                    JsonValueKind.Object when item.TryGetProperty("governorate", out var property) => property.GetString(),
                    _ => null,
                };

                if (string.Equals(value?.Trim(), governorate.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }
}
