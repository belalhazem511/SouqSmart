using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>
/// PostgreSQL implementation of the installation port. Request mutations lock the request row,
/// duplicate open requests are serialized by an advisory lock on the item-set key, and the
/// partial unique index on open item sets is the database's own backstop.
/// </summary>
public sealed class InstallationStore(SouqSmartDbContext db) : IInstallationStore
{
    private static readonly InstallationRequestStatus[] OpenStatuses =
    [
        InstallationRequestStatus.Requested,
        InstallationRequestStatus.Assigned,
        InstallationRequestStatus.Scheduled,
        InstallationRequestStatus.InProgress,
    ];

    public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken) => BeginAsync(cancellationToken);

    public async Task<DateTimeOffset> GetTransactionNowAsync(CancellationToken cancellationToken) =>
        await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT now() AS \"Value\"").SingleAsync(cancellationToken);

    private async Task<ITransactionScope> BeginAsync(CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        return new InstallationTransactionScope(transaction);
    }

    private sealed class InstallationTransactionScope(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction)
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
        if (sequence != "installation_request_numbers")
        {
            throw new ArgumentOutOfRangeException(nameof(sequence), sequence, "unknown sequence");
        }

        return await db.Database
            .SqlQuery<long>($"SELECT nextval('installation_request_numbers') AS \"Value\"")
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

    public Task<Order?> FindOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
        db.Orders.AsNoTracking().FirstOrDefaultAsync(row => row.Id == orderId, cancellationToken);

    public async Task<IReadOnlyList<OrderItem>> ListOrderItemsAsync(
        IReadOnlyCollection<Guid> orderItemIds,
        CancellationToken cancellationToken) =>
        await db.OrderItems.AsNoTracking()
            .Where(row => orderItemIds.Contains(row.Id))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<VendorOrder>> ListVendorOrdersAsync(Guid orderId, CancellationToken cancellationToken) =>
        await db.VendorOrders.AsNoTracking()
            .Where(row => row.OrderId == orderId)
            .ToListAsync(cancellationToken);

    public async Task<Guid?> FindCustomerProfileIdAsync(Guid customerUserId, CancellationToken cancellationToken) =>
        await db.CustomerProfiles.AsNoTracking()
            .Where(profile => profile.UserId == customerUserId)
            .Select(profile => (Guid?)profile.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<Address?> FindOwnedAddressAsync(
        Guid customerUserId,
        Guid addressId,
        CancellationToken cancellationToken)
    {
        var profileId = await FindCustomerProfileIdAsync(customerUserId, cancellationToken);
        if (profileId is null) return null;

        return await db.Addresses.AsNoTracking().FirstOrDefaultAsync(
            address => address.Id == addressId
                       && address.CustomerProfileId == profileId
                       && address.ArchivedAt == null,
            cancellationToken);
    }

    public Task<ServiceProvider?> FindProviderAsync(Guid providerId, CancellationToken cancellationToken) =>
        db.ServiceProviders.FirstOrDefaultAsync(row => row.Id == providerId, cancellationToken);

    public Task<ServiceProvider?> FindProviderByUserIdAsync(Guid userId, CancellationToken cancellationToken) =>
        db.ServiceProviders.FirstOrDefaultAsync(row => row.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<ServiceProvider>> ListCoveringProvidersAsync(
        string governorate,
        string city,
        CancellationToken cancellationToken)
    {
        var eligible = await db.ServiceProviders.AsNoTracking()
            .Where(provider => provider.Status == ServiceProviderStatus.Approved && provider.IsVerified)
            .ToListAsync(cancellationToken);
        if (eligible.Count == 0) return [];

        var companyIds = eligible
            .Where(provider => provider.CompanyId is not null)
            .Select(provider => provider.CompanyId!.Value)
            .Distinct()
            .ToArray();

        var coveredCompanies = companyIds.Length == 0
            ? new HashSet<Guid>()
            : (await db.ServiceAreas.AsNoTracking()
                .Where(area => companyIds.Contains(area.CompanyId)
                               && area.IsActive
                               && (area.ServiceKind == ServiceKind.Installation || area.ServiceKind == ServiceKind.Both)
                               && area.Governorate == governorate
                               && (area.City == city || area.City == ""))
                .Select(area => area.CompanyId)
                .Distinct()
                .ToListAsync(cancellationToken))
                .ToHashSet();

        return eligible
            .Where(provider => provider.CompanyId is { } companyId
                ? coveredCompanies.Contains(companyId)
                : CoversGovernorate(provider.CoverageGovernorates, governorate))
            .OrderByDescending(provider => provider.RatingAverage)
            .ThenBy(provider => provider.NameEn, StringComparer.Ordinal)
            .ToArray();
    }

    public async Task<bool> AreaHasInstallationServiceAsync(
        string governorate,
        string city,
        CancellationToken cancellationToken)
    {
        var hasArea = await db.ServiceAreas.AsNoTracking().AnyAsync(
            area => area.IsActive
                    && (area.ServiceKind == ServiceKind.Installation || area.ServiceKind == ServiceKind.Both)
                    && area.Governorate == governorate
                    && (area.City == city || area.City == ""),
            cancellationToken);

        if (hasArea) return true;

        var providers = await ListCoveringProvidersAsync(governorate, city, cancellationToken);
        return providers.Count > 0;
    }

    public async Task<IReadOnlyList<ServiceProvider>> ListProvidersByIdsAsync(
        IReadOnlyCollection<Guid> providerIds,
        CancellationToken cancellationToken) =>
        await db.ServiceProviders.AsNoTracking()
            .Where(provider => providerIds.Contains(provider.Id))
            .ToListAsync(cancellationToken);

    public Task AddRequestAsync(InstallationRequest request, CancellationToken cancellationToken)
    {
        db.InstallationRequests.Add(request);
        return Task.CompletedTask;
    }

    public Task<InstallationRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken) =>
        db.InstallationRequests.FirstOrDefaultAsync(row => row.Id == id, cancellationToken);

    public Task<InstallationRequest?> FindOwnedRequestAsync(
        Guid customerUserId,
        Guid id,
        CancellationToken cancellationToken) =>
        db.InstallationRequests.FirstOrDefaultAsync(
            row => row.Id == id && row.CustomerUserId == customerUserId, cancellationToken);

    public Task<InstallationRequest?> FindOpenByItemSetAsync(
        Guid customerUserId,
        string openItemSetKey,
        CancellationToken cancellationToken) =>
        db.InstallationRequests
            .Where(row => row.CustomerUserId == customerUserId
                          && row.OpenItemSetKey == openItemSetKey
                          && OpenStatuses.Contains(row.Status))
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<InstallationRequest?> LockRequestAsync(Guid id, CancellationToken cancellationToken) =>
        db.InstallationRequests
            .FromSqlInterpolated($"SELECT * FROM installation_requests WHERE id = {id} FOR UPDATE")
            .FirstOrDefaultAsync(cancellationToken);

    public async Task AcquireItemSetLockAsync(
        Guid customerUserId,
        string openItemSetKey,
        CancellationToken cancellationToken)
    {
        var key = $"installation:{customerUserId}:{openItemSetKey}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
            cancellationToken);
    }

    public async Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> ListCustomerRequestsAsync(
        Guid customerUserId,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.InstallationRequests.AsNoTracking()
            .Where(row => row.CustomerUserId == customerUserId);
        query = ApplyFilters(query, statuses, createdFrom, createdTo);
        return await PageAsync(query, sort, pageIndex, pageSize, cancellationToken);
    }

    public async Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> ListAdminRequestsAsync(
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.InstallationRequests.AsNoTracking().AsQueryable();
        query = ApplyFilters(query, statuses, createdFrom, createdTo);
        return await PageAsync(query, sort, pageIndex, pageSize, cancellationToken);
    }

    public async Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> ListProviderRequestsAsync(
        Guid providerId,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.InstallationRequests.AsNoTracking()
            .Where(row => row.ServiceProviderId == providerId);
        query = ApplyFilters(query, statuses, createdFrom, createdTo);
        return await PageAsync(query, sort, pageIndex, pageSize, cancellationToken);
    }

    public Task AddAppointmentAsync(InstallationAppointment appointment, CancellationToken cancellationToken)
    {
        db.InstallationAppointments.Add(appointment);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Serializes slot-capacity decisions (assign/reschedule) for one provider so two requests
    /// cannot both observe a free slot and overbook it. Always acquired after any request-row lock.
    /// </summary>
    public async Task AcquireProviderScheduleLockAsync(Guid providerId, CancellationToken cancellationToken)
    {
        var key = $"installation:provider:{providerId}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
            cancellationToken);
    }

    public Task<InstallationAppointment?> FindAppointmentAsync(Guid appointmentId, CancellationToken cancellationToken) =>
        db.InstallationAppointments.FirstOrDefaultAsync(row => row.Id == appointmentId, cancellationToken);

    public async Task<IReadOnlyList<InstallationAppointment>> ListAppointmentsAsync(
        Guid requestId,
        CancellationToken cancellationToken) =>
        await db.InstallationAppointments.AsNoTracking()
            .Where(row => row.InstallationRequestId == requestId)
            .OrderBy(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

    public Task<InstallationAppointment?> FindLatestAppointmentAsync(
        Guid requestId,
        CancellationToken cancellationToken) =>
        db.InstallationAppointments
            .Where(row => row.InstallationRequestId == requestId)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int> CountOverlappingAppointmentsAsync(
        Guid providerId,
        DateTimeOffset start,
        DateTimeOffset end,
        Guid? excludeAppointmentId,
        CancellationToken cancellationToken) =>
        db.InstallationAppointments.AsNoTracking().CountAsync(
            row => row.ServiceProviderId == providerId
                   && row.ScheduledStart < end
                   && row.ScheduledEnd > start
                   && (row.Status == InstallationAppointmentStatus.Requested
                       || row.Status == InstallationAppointmentStatus.Scheduled
                       || row.Status == InstallationAppointmentStatus.InProgress)
                   && (excludeAppointmentId == null || row.Id != excludeAppointmentId),
            cancellationToken);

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

    private async Task<(IReadOnlyList<InstallationRequest> Items, int TotalCount)> PageAsync(
        IQueryable<InstallationRequest> query,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var ordered = ApplySort(query, sort);
        var rows = await ordered
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (rows, total);
    }

    private static IQueryable<InstallationRequest> ApplyFilters(
        IQueryable<InstallationRequest> query,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo)
    {
        if (statuses.Count > 0)
        {
            var parsed = statuses.Select(ParseStatus).ToArray();
            query = query.Where(row => parsed.Contains(row.Status));
        }

        if (createdFrom is { } from) query = query.Where(row => row.CreatedAt >= from);
        if (createdTo is { } to) query = query.Where(row => row.CreatedAt <= to);
        return query;
    }

    private IOrderedQueryable<InstallationRequest> ApplySort(IQueryable<InstallationRequest> query, string sort)
    {
        var descending = sort.StartsWith("-", StringComparison.Ordinal);
        var field = descending ? sort[1..] : sort;

        return field switch
        {
            "appointment.scheduledAt" => descending
                ? query.OrderByDescending(row => db.InstallationAppointments
                        .Where(appointment => appointment.InstallationRequestId == row.Id)
                        .OrderByDescending(appointment => appointment.CreatedAt)
                        .ThenByDescending(appointment => appointment.Id)
                        .Select(appointment => (DateTimeOffset?)appointment.ScheduledStart)
                        .FirstOrDefault())
                    .ThenByDescending(row => row.CreatedAt)
                    .ThenByDescending(row => row.Id)
                : query.OrderBy(row => db.InstallationAppointments
                        .Where(appointment => appointment.InstallationRequestId == row.Id)
                        .OrderByDescending(appointment => appointment.CreatedAt)
                        .ThenByDescending(appointment => appointment.Id)
                        .Select(appointment => (DateTimeOffset?)appointment.ScheduledStart)
                        .FirstOrDefault())
                    .ThenBy(row => row.CreatedAt)
                    .ThenBy(row => row.Id),
            "status" => descending
                ? query.OrderByDescending(row => row.Status).ThenByDescending(row => row.Id)
                : query.OrderBy(row => row.Status).ThenBy(row => row.Id),
            _ => descending
                ? query.OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
                : query.OrderBy(row => row.CreatedAt).ThenBy(row => row.Id),
        };
    }

    private static InstallationRequestStatus ParseStatus(string value) =>
        Enum.TryParse<InstallationRequestStatus>(value, true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw new BusinessRuleException(ErrorCodes.InvalidFilter);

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
