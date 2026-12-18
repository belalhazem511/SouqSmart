using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Installations;

public sealed record ListAdminInstallationsQuery(
    IReadOnlyList<string>? Statuses,
    DateTimeOffset? CreatedFrom,
    DateTimeOffset? CreatedTo,
    string? Sort,
    int PageIndex,
    int PageSize) : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<InstallationSummaryDto>>;

public sealed class ListAdminInstallationsHandler(IInstallationStore store, ICallerContextAccessor callers)
    : IRequestHandler<ListAdminInstallationsQuery, PaginatedResponse<InstallationSummaryDto>>
{
    private static readonly string[] ValidSorts = ["requestedAt", "appointment.scheduledAt", "status"];

    public async Task<PaginatedResponse<InstallationSummaryDto>> Handle(
        ListAdminInstallationsQuery request,
        CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.AdminInstallationsRead) && !caller.Has(Permissions.AdminInstallationsManage))
        {
            throw new ForbiddenException();
        }

        if (request.PageIndex < 1 || request.PageSize is < 1 or > 100)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (request.CreatedFrom is { } from && request.CreatedTo is { } to && from > to)
        {
            throw new BusinessRuleException(ErrorCodes.InvalidFilter);
        }

        var statuses = ListInstallationsHandler.NormalizeStatuses(request.Statuses);
        var sort = ListInstallationsHandler.NormalizeSort(request.Sort, ValidSorts);
        var (items, total) = await store.ListAdminRequestsAsync(
            statuses,
            request.CreatedFrom,
            request.CreatedTo,
            sort,
            request.PageIndex,
            request.PageSize,
            cancellationToken);
        var data = new List<InstallationSummaryDto>(items.Count);
        foreach (var item in items)
        {
            data.Add(await InstallationDetailBuilder.BuildSummaryAsync(store, item, cancellationToken));
        }

        return new PaginatedResponse<InstallationSummaryDto>(request.PageIndex, request.PageSize, total, data);
    }
}

public sealed record AssignInstallationCommand(
    Guid Id,
    Guid ServiceProviderId,
    DateTimeOffset? ScheduledStart,
    DateTimeOffset? ScheduledEnd) : IRequireAuthenticatedCaller, IRequest<InstallationDetailDto>;

public sealed class AssignInstallationHandler(
    IInstallationStore store,
    IFileAssetStore files,
    IInstallationSettings settings,
    ICallerContextAccessor callers) : IRequestHandler<AssignInstallationCommand, InstallationDetailDto>
{
    public async Task<InstallationDetailDto> Handle(AssignInstallationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.AdminInstallationsManage)) throw new ForbiddenException();
        if (request.ServiceProviderId == Guid.Empty) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if ((request.ScheduledStart is null) != (request.ScheduledEnd is null))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (request.ScheduledStart is { } startInput && request.ScheduledEnd is { } endInput && endInput <= startInput)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var row = await store.LockRequestAsync(request.Id, cancellationToken);
        if (row is null) throw new NotFoundException();
        var now = await store.GetTransactionNowAsync(cancellationToken);

        if (row.Status is not (InstallationRequestStatus.Requested or InstallationRequestStatus.Assigned))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var provider = await store.FindProviderAsync(request.ServiceProviderId, cancellationToken)
            ?? throw new NotFoundException();
        if (!provider.IsEligibleForAssignment)
        {
            throw new BusinessRuleException(ErrorCodes.ProviderNotAvailable);
        }

        var (governorate, city) = InstallationJson.AddressLocation(row.AddressSnapshot);
        var covering = await store.ListCoveringProvidersAsync(governorate, city, cancellationToken);
        if (covering.All(candidate => candidate.Id != provider.Id))
        {
            throw new BusinessRuleException(ErrorCodes.ProviderNotAvailable)
            {
                Detail = $"{city}, {governorate}",
            };
        }

        await store.AcquireProviderScheduleLockAsync(provider.Id, cancellationToken);
        var latest = await store.FindLatestAppointmentAsync(row.Id, cancellationToken);
        DateTimeOffset start;
        DateTimeOffset end;

        if (latest is not null && latest.Status == InstallationAppointmentStatus.Requested)
        {
            start = latest.ScheduledStart;
            end = latest.ScheduledEnd;
            if (await store.CountOverlappingAppointmentsAsync(provider.Id, start, end, latest.Id, cancellationToken)
                >= settings.SlotCapacityPerWindow)
            {
                throw new BusinessRuleException(ErrorCodes.AppointmentSlotUnavailable);
            }
        }
        else if (request.ScheduledStart is { } scheduledStart && request.ScheduledEnd is { } scheduledEnd)
        {
            start = scheduledStart.ToUniversalTime();
            end = scheduledEnd.ToUniversalTime();
            var window = new PreferredWindowInput(
                DateOnly.FromDateTime(start.UtcDateTime),
                TimeOnly.FromDateTime(start.UtcDateTime),
                TimeOnly.FromDateTime(end.UtcDateTime));
            if (end.Date != start.Date)
            {
                throw new BusinessRuleException(ErrorCodes.AppointmentSlotUnavailable);
            }

            InstallationRules.ValidateWindows([window], settings);
            await InstallationRules.EnsureSlotAvailableAsync(
                store, settings, provider.Id, window, null, cancellationToken);
        }
        else
        {
            var windows = InstallationJson.ParseWindows(row.PreferredWindows);
            if (windows.Count == 0) throw new BusinessRuleException(ErrorCodes.AppointmentSlotUnavailable);
            var selected = windows[0];
            start = selected.StartUtc;
            end = selected.EndUtc;
            InstallationRules.ValidateWindows([selected], settings);
            await InstallationRules.EnsureSlotAvailableAsync(
                store, settings, provider.Id, selected, null, cancellationToken);
        }

        row.Assign(provider.Id, now);
        await store.AddAuditAsync(
            AuditLog.Record(
                "InstallationAssigned",
                nameof(InstallationRequest),
                row.Id.ToString(),
                now,
                caller.UserId,
                actorRole: "Admin",
                data: InstallationRules.StatusData(row.Status)),
            cancellationToken);

        if (latest is not null && latest.Status == InstallationAppointmentStatus.Requested)
        {
            if (latest.ServiceProviderId != provider.Id)
            {
                latest.AssignProvider(provider.Id, now);
            }

            latest.MarkScheduled(now);
            row.Schedule(latest.ScheduledStart, now);
        }
        else
        {
            var window = new PreferredWindowInput(
                DateOnly.FromDateTime(start.UtcDateTime),
                TimeOnly.FromDateTime(start.UtcDateTime),
                TimeOnly.FromDateTime(end.UtcDateTime));
            if (end.Date != start.Date)
            {
                throw new BusinessRuleException(ErrorCodes.AppointmentSlotUnavailable);
            }

            InstallationRules.ValidateWindows([window], settings);
            if (latest is not null
                && latest.Status is not (InstallationAppointmentStatus.Cancelled
                    or InstallationAppointmentStatus.Rescheduled
                    or InstallationAppointmentStatus.Failed))
            {
                latest.MarkRescheduled("Reassigned", now);
            }

            var appointment = InstallationAppointment.Create(
                row.Id,
                provider.Id,
                start,
                end,
                InstallationAppointmentStatus.Scheduled,
                now);
            await store.AddAppointmentAsync(appointment, cancellationToken);
            row.Schedule(start, now);
        }

        await store.AddAuditAsync(
            AuditLog.Record(
                "InstallationScheduled",
                nameof(InstallationRequest),
                row.Id.ToString(),
                now,
                caller.UserId,
                actorRole: "Admin",
                data: InstallationRules.StatusData(row.Status)),
            cancellationToken);

        await store.AddNotificationAsync(
            Notification.Create(
                row.CustomerUserId,
                "InstallationScheduled",
                "تمت جدولة التركيب",
                "Installation scheduled",
                $"تم تعيين مزود وموعد لطلب التركيب {row.RequestNumber}",
                $"A provider and appointment were scheduled for installation {row.RequestNumber}.",
                now,
                link: "/installations/" + row.Id),
            cancellationToken);

        if (provider.UserId is { } providerUserId)
        {
            await store.AddNotificationAsync(
                Notification.Create(
                    providerUserId,
                    "InstallationAssigned",
                    "تم إسناد تركيب",
                    "Installation assigned",
                    $"تم إسناد طلب التركيب {row.RequestNumber} إليك",
                    $"Installation request {row.RequestNumber} was assigned to you.",
                    now,
                    link: "/provider/installations/" + row.Id),
                cancellationToken);
        }

        await store.SaveChangesAsync(cancellationToken);
        var detail = await InstallationDetailBuilder.BuildAsync(
            store, files, row, false, true, null, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return detail;
    }
}
