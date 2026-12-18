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

public sealed record ListProviderInstallationsQuery(
    IReadOnlyList<string>? Statuses,
    DateTimeOffset? CreatedFrom,
    DateTimeOffset? CreatedTo,
    string? Sort,
    int PageIndex,
    int PageSize) : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<InstallationSummaryDto>>;

public sealed class ListProviderInstallationsHandler(IInstallationStore store, ICallerContextAccessor callers)
    : IRequestHandler<ListProviderInstallationsQuery, PaginatedResponse<InstallationSummaryDto>>
{
    private static readonly string[] ValidSorts = ["requestedAt", "appointment.scheduledAt", "status"];

    public async Task<PaginatedResponse<InstallationSummaryDto>> Handle(
        ListProviderInstallationsQuery request,
        CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ProviderInstallationRead) && !caller.Has(Permissions.ProviderInstallationWrite))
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

        var provider = await store.FindProviderByUserIdAsync(caller.UserId, cancellationToken);
        if (provider is null)
        {
            return new PaginatedResponse<InstallationSummaryDto>(request.PageIndex, request.PageSize, 0, []);
        }

        var (items, total) = await store.ListProviderRequestsAsync(
            provider.Id,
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

public sealed record StartInstallationCommand(Guid Id) : IRequireAuthenticatedCaller, IRequest<InstallationDetailDto>;

public sealed class StartInstallationHandler(
    IInstallationStore store,
    IFileAssetStore files,
    ICallerContextAccessor callers) : IRequestHandler<StartInstallationCommand, InstallationDetailDto>
{
    public async Task<InstallationDetailDto> Handle(StartInstallationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ProviderInstallationWrite)) throw new ForbiddenException();
        var provider = await store.FindProviderByUserIdAsync(caller.UserId, cancellationToken)
            ?? throw new NotFoundException();

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var row = await store.LockRequestAsync(request.Id, cancellationToken);
        if (row is null || row.ServiceProviderId != provider.Id) throw new NotFoundException();
        var now = await store.GetTransactionNowAsync(cancellationToken);

        var latest = await store.FindLatestAppointmentAsync(row.Id, cancellationToken);
        if (latest is null || latest.ServiceProviderId != provider.Id)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (row.Status != InstallationRequestStatus.Scheduled
            || latest.Status != InstallationAppointmentStatus.Scheduled)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        row.Start(now);
        latest.Start(now);

        await store.AddAuditAsync(
            AuditLog.Record(
                "InstallationStarted",
                nameof(InstallationRequest),
                row.Id.ToString(),
                now,
                caller.UserId,
                actorRole: "Provider",
                data: InstallationRules.StatusData(row.Status)),
            cancellationToken);

        await store.SaveChangesAsync(cancellationToken);
        var detail = await InstallationDetailBuilder.BuildAsync(
            store, files, row, false, false, provider.Id, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return detail;
    }
}

public sealed record CompleteInstallationCommand(
    Guid Id,
    Guid EvidenceFileId,
    string? Notes,
    string? TechnicianName) : IRequireAuthenticatedCaller, IRequest<InstallationDetailDto>;

public sealed class CompleteInstallationHandler(
    IInstallationStore store,
    IFileAssetStore files,
    ICallerContextAccessor callers) : IRequestHandler<CompleteInstallationCommand, InstallationDetailDto>
{
    public async Task<InstallationDetailDto> Handle(CompleteInstallationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ProviderInstallationWrite)) throw new ForbiddenException();
        if (request.EvidenceFileId == Guid.Empty) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (request.Notes is { Length: > 1000 }) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (request.TechnicianName is { Length: > 200 }) throw new BusinessRuleException(ErrorCodes.ValidationError);

        var provider = await store.FindProviderByUserIdAsync(caller.UserId, cancellationToken)
            ?? throw new NotFoundException();
        var evidence = await files.FindOwnedAsync(request.EvidenceFileId, caller.UserId, cancellationToken)
            ?? throw new NotFoundException();
        if (evidence.Purpose != "InstallationEvidence")
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var row = await store.LockRequestAsync(request.Id, cancellationToken);
        if (row is null || row.ServiceProviderId != provider.Id) throw new NotFoundException();
        var now = await store.GetTransactionNowAsync(cancellationToken);

        var latest = await store.FindLatestAppointmentAsync(row.Id, cancellationToken);
        if (latest is null || latest.ServiceProviderId != provider.Id)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (row.Status != InstallationRequestStatus.InProgress
            || latest.Status != InstallationAppointmentStatus.InProgress)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        latest.CompleteWithEvidence(request.EvidenceFileId, request.Notes, now, request.TechnicianName);
        row.RecordCompletionEvidence(now);
        await store.AddAuditAsync(
            AuditLog.Record(
                "InstallationEvidenceRecorded",
                nameof(InstallationRequest),
                row.Id.ToString(),
                now,
                caller.UserId,
                actorRole: "Provider",
                data: InstallationRules.StatusData(row.Status, request.Notes)),
            cancellationToken);

        await store.AddNotificationAsync(
            Notification.Create(
                row.CustomerUserId,
                "InstallationAwaitingConfirmation",
                "بانتظار تأكيد التركيب",
                "Installation awaiting confirmation",
                $"أضاف المزود دليل إتمام التركيب {row.RequestNumber}. يرجى تأكيد الإتمام.",
                $"The provider added completion evidence for installation {row.RequestNumber}. Please confirm completion.",
                now,
                link: "/installations/" + row.Id),
            cancellationToken);

        await store.SaveChangesAsync(cancellationToken);
        var detail = await InstallationDetailBuilder.BuildAsync(
            store, files, row, false, false, provider.Id, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return detail;
    }
}

public sealed record FailInstallationCommand(Guid Id, string? Reason) : IRequireAuthenticatedCaller, IRequest<InstallationDetailDto>;

public sealed class FailInstallationHandler(
    IInstallationStore store,
    IFileAssetStore files,
    ICallerContextAccessor callers) : IRequestHandler<FailInstallationCommand, InstallationDetailDto>
{
    public async Task<InstallationDetailDto> Handle(FailInstallationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ProviderInstallationWrite)) throw new ForbiddenException();
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 1000)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var provider = await store.FindProviderByUserIdAsync(caller.UserId, cancellationToken)
            ?? throw new NotFoundException();
        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var row = await store.LockRequestAsync(request.Id, cancellationToken);
        if (row is null || row.ServiceProviderId != provider.Id) throw new NotFoundException();
        var now = await store.GetTransactionNowAsync(cancellationToken);

        var latest = await store.FindLatestAppointmentAsync(row.Id, cancellationToken);
        if (latest is null || latest.ServiceProviderId != provider.Id)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (row.Status != InstallationRequestStatus.InProgress
            || latest.Status != InstallationAppointmentStatus.InProgress)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        latest.MarkFailed(request.Reason, now);
        row.FailByProvider(request.Reason, now);
        await store.AddAuditAsync(
            AuditLog.Record(
                "InstallationFailed",
                nameof(InstallationRequest),
                row.Id.ToString(),
                now,
                caller.UserId,
                actorRole: "Provider",
                data: InstallationRules.StatusData(row.Status, request.Reason)),
            cancellationToken);

        await store.AddNotificationAsync(
            Notification.Create(
                row.CustomerUserId,
                "InstallationFailed",
                "فشل التركيب",
                "Installation failed",
                $"تعذر إتمام طلب التركيب {row.RequestNumber}: {request.Reason}",
                $"Installation request {row.RequestNumber} failed: {request.Reason}",
                now,
                link: "/installations/" + row.Id),
            cancellationToken);

        foreach (var adminId in await store.ListAdminUserIdsAsync(cancellationToken))
        {
            await store.AddNotificationAsync(
                Notification.Create(
                    adminId,
                    "InstallationFailed",
                    "فشل التركيب",
                    "Installation failed",
                    $"فشل طلب التركيب {row.RequestNumber}: {request.Reason}",
                    $"Installation request {row.RequestNumber} failed: {request.Reason}",
                    now,
                    link: "/admin/installations/" + row.Id),
                cancellationToken);
        }

        await store.SaveChangesAsync(cancellationToken);
        var detail = await InstallationDetailBuilder.BuildAsync(
            store, files, row, false, false, provider.Id, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return detail;
    }
}
