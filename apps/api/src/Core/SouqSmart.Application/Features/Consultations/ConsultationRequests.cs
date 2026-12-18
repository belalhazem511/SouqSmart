using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Consultations;

public sealed record CreateConsultationCommand(
    string? Topic,
    string? Description,
    string? PreferredChannel,
    IReadOnlyList<ConsultationSlotInput>? PreferredSlots,
    ConsultationContactInput? Contact,
    IReadOnlyList<Guid>? AttachmentFileAssetIds) : IRequireAuthenticatedCaller, IRequest<ConsultationDetailDto>;

public sealed class CreateConsultationHandler(
    IConsultationStore store,
    IFileAssetStore files,
    IConsultationSettings settings,
    ICallerContextAccessor callers) : IRequestHandler<CreateConsultationCommand, ConsultationDetailDto>
{
    public async Task<ConsultationDetailDto> Handle(CreateConsultationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ConsultationWrite)) throw new ForbiddenException();

        if (string.IsNullOrWhiteSpace(request.Topic)
            || !Enum.TryParse<ConsultationTopic>(request.Topic, true, out var topic)
            || !Enum.IsDefined(topic))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 2000)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (string.IsNullOrWhiteSpace(request.PreferredChannel)
            || !Enum.TryParse<ConsultationChannel>(request.PreferredChannel, true, out var channel)
            || !Enum.IsDefined(channel))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (request.Contact is null || string.IsNullOrWhiteSpace(request.Contact.Name) || string.IsNullOrWhiteSpace(request.Contact.Phone)
            || request.Contact.Name.Trim().Length > 200 || request.Contact.Phone.Trim().Length > 32)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        ConsultationRules.ValidateSlots(request.PreferredSlots);

        if (!settings.IsChannelEnabled(channel))
        {
            throw new BusinessRuleException(ErrorCodes.FeatureDisabled);
        }

        if (settings.PaidConsultationEnabled && !settings.PricingApproved)
        {
            throw new BusinessRuleException(ErrorCodes.PolicyTbd);
        }

        var attachmentIds = (request.AttachmentFileAssetIds ?? []).Distinct().ToArray();
        foreach (var attachmentId in attachmentIds)
        {
            if (await files.FindOwnedAsync(attachmentId, caller.UserId, cancellationToken) is null)
            {
                throw new NotFoundException();
            }
        }

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        await store.AcquireDuplicateLockAsync(caller.UserId, topic, cancellationToken);
        var now = await store.GetTransactionNowAsync(cancellationToken);
        var existing = await store.FindOpenDuplicateAsync(
            caller.UserId, topic, now - settings.DuplicateWindow, cancellationToken);
        if (existing is not null)
        {
            throw new BusinessRuleException(ErrorCodes.Conflict) { Detail = existing.Id.ToString() };
        }

        var businessProfile = await store.FindBusinessProfileAsync(caller.UserId, cancellationToken);
        var number = await store.NextSequenceAsync("consultation_request_numbers", cancellationToken);
        var requestNumber = "CR-" + now.Year.ToString("D4", System.Globalization.CultureInfo.InvariantCulture)
            + "-" + number.ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
        var entity = ConsultationRequest.Create(
            requestNumber,
            caller.UserId,
            businessProfile?.Id,
            topic,
            request.Description.Trim(),
            channel,
            request.Contact.Name!,
            request.Contact.Phone!,
            ConsultationJson.SerializeSlots(request.PreferredSlots),
            ConsultationJson.SerializeGuids(attachmentIds),
            request.PreferredSlots is { Count: > 0 } ? request.PreferredSlots[0].Date : null,
            now);

        await store.AddRequestAsync(entity, cancellationToken);
        await store.AddAuditAsync(
            AuditLog.Record(
                "ConsultationRequested",
                nameof(ConsultationRequest),
                entity.Id.ToString(),
                now,
                caller.UserId,
                actorRole: "Customer",
                data: ConsultationJson.StatusData(entity.Status)),
            cancellationToken);

        foreach (var adminId in await store.ListAdminUserIdsAsync(cancellationToken))
        {
            await store.AddNotificationAsync(
                Notification.Create(
                    adminId,
                    "ConsultationRequested",
                    "طلب استشارة جديد",
                    "New consultation request",
                    $"طلب استشارة جديد {entity.RequestNumber}",
                    $"New consultation request {entity.RequestNumber}",
                    now,
                    link: "/admin/consultations/" + entity.Id),
                cancellationToken);
        }

        await store.SaveChangesAsync(cancellationToken);
        var detail = await ConsultationDetailBuilder.BuildAsync(store, files, entity, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return detail;
    }
}

public sealed record ListConsultationsQuery(
    IReadOnlyList<string>? Statuses,
    DateTimeOffset? CreatedFrom,
    DateTimeOffset? CreatedTo,
    string? Sort,
    int PageIndex,
    int PageSize) : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<ConsultationSummaryDto>>;

public sealed class ListConsultationsHandler(IConsultationStore store, ICallerContextAccessor callers)
    : IRequestHandler<ListConsultationsQuery, PaginatedResponse<ConsultationSummaryDto>>
{
    private static readonly string[] ValidSorts = ["requestedAt", "scheduledAt", "status"];

    public async Task<PaginatedResponse<ConsultationSummaryDto>> Handle(
        ListConsultationsQuery request,
        CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ConsultationRead)) throw new ForbiddenException();
        if (request.PageIndex < 1 || request.PageSize is < 1 or > 100)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (request.CreatedFrom is { } from && request.CreatedTo is { } to && from > to)
        {
            throw new BusinessRuleException(ErrorCodes.InvalidFilter);
        }

        var statuses = (request.Statuses ?? [])
            .SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var normalizedStatuses = new List<string>(statuses.Length);
        foreach (var status in statuses)
        {
            if (!Enum.TryParse<ConsultationRequestStatus>(status, true, out var parsed))
            {
                throw new BusinessRuleException(ErrorCodes.InvalidFilter);
            }

            normalizedStatuses.Add(parsed.ToString());
        }

        var sort = string.IsNullOrWhiteSpace(request.Sort) ? "-requestedAt" : request.Sort.Trim();
        var sortField = sort.StartsWith('-') ? sort[1..] : sort;
        if (!ValidSorts.Contains(sortField, StringComparer.Ordinal))
        {
            throw new BusinessRuleException(ErrorCodes.InvalidSort);
        }

        var (items, total) = await store.ListCustomerRequestsAsync(
            caller.UserId,
            normalizedStatuses,
            request.CreatedFrom,
            request.CreatedTo,
            sort,
            request.PageIndex,
            request.PageSize,
            cancellationToken);

        var userCache = new Dictionary<Guid, UserAccount?>();
        var data = new List<ConsultationSummaryDto>(items.Count);
        foreach (var item in items)
        {
            string? consultantName = null;
            if (item.AssignedToUserId is { } consultantId)
            {
                if (!userCache.TryGetValue(consultantId, out var user))
                {
                    user = await store.FindUserAsync(consultantId, cancellationToken);
                    userCache[consultantId] = user;
                }

                consultantName = user?.DisplayName;
            }

            data.Add(new ConsultationSummaryDto(
                item.Id,
                item.RequestNumber,
                item.Topic.ToString(),
                item.Status.ToString(),
                item.CreatedAt,
                item.ScheduledAt,
                consultantName,
                ConsultationRules.CanCancel(item)));
        }

        return new PaginatedResponse<ConsultationSummaryDto>(request.PageIndex, request.PageSize, total, data);
    }
}

public sealed record GetConsultationQuery(Guid Id) : IRequireAuthenticatedCaller, IRequest<ConsultationDetailDto>;

public sealed class GetConsultationHandler(
    IConsultationStore store,
    IFileAssetStore files,
    ICallerContextAccessor callers) : IRequestHandler<GetConsultationQuery, ConsultationDetailDto>
{
    public async Task<ConsultationDetailDto> Handle(GetConsultationQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        var isAdmin = caller.Has(Permissions.AdminInstallationsRead) || caller.Has(Permissions.AdminInstallationsManage);
        if (!caller.Has(Permissions.ConsultationRead) && !isAdmin) throw new ForbiddenException();

        var row = await store.FindRequestAsync(request.Id, cancellationToken);
        if (row is null) throw new NotFoundException();
        var owns = row.CustomerUserId == caller.UserId;
        var assigned = row.AssignedToUserId == caller.UserId;
        if (!owns && !assigned && !isAdmin)
        {
            throw new NotFoundException();
        }

        return await ConsultationDetailBuilder.BuildAsync(store, files, row, cancellationToken);
    }
}
