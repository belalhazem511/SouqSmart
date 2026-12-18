using System.Text.Json;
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

public sealed record CreateInstallationCommand(
    Guid OrderId,
    IReadOnlyList<Guid>? OrderItemIds,
    Guid? AddressId,
    InstallationInlineAddressInput? Address,
    IReadOnlyList<PreferredWindowInput>? PreferredWindows,
    InstallationContactInput? Contact,
    string? Notes,
    string? AccessNotes) : IRequireAuthenticatedCaller, IRequest<InstallationCreateResult>;

public sealed class CreateInstallationHandler(
    IInstallationStore store,
    IFileAssetStore files,
    IInstallationSettings settings,
    ICallerContextAccessor callers) : IRequestHandler<CreateInstallationCommand, InstallationCreateResult>
{
    public async Task<InstallationCreateResult> Handle(CreateInstallationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.InstallationWrite)) throw new ForbiddenException();

        if (request.OrderId == Guid.Empty || request.OrderItemIds is null || request.OrderItemIds.Count == 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var itemIds = request.OrderItemIds.Distinct().ToArray();
        if (itemIds.Length != request.OrderItemIds.Count || itemIds.Contains(Guid.Empty))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (request.Contact is null || string.IsNullOrWhiteSpace(request.Contact.Name) || string.IsNullOrWhiteSpace(request.Contact.Phone)
            || request.Contact.Name.Trim().Length > 200 || request.Contact.Phone.Trim().Length > 32
            || request.Notes is { Length: > 1000 } || request.AccessNotes is { Length: > 1000 })
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (request.AddressId is not null && request.Address is not null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (request.AddressId is null && request.Address is null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        InstallationRules.ValidateWindows(request.PreferredWindows, settings);
        var windows = request.PreferredWindows!;
        var openKey = InstallationJson.OpenItemSetKey(itemIds);

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        await store.AcquireItemSetLockAsync(caller.UserId, openKey, cancellationToken);
        var now = await store.GetTransactionNowAsync(cancellationToken);
        var existing = await store.FindOpenByItemSetAsync(caller.UserId, openKey, cancellationToken);
        if (existing is not null)
        {
            var existingDetail = await InstallationDetailBuilder.BuildAsync(
                store, files, existing, true, false, null, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new InstallationCreateResult(existingDetail, false);
        }

        var order = await store.FindOrderAsync(request.OrderId, cancellationToken);
        if (order is null || order.CustomerUserId != caller.UserId)
        {
            throw new NotFoundException();
        }

        var items = await store.ListOrderItemsAsync(itemIds, cancellationToken);
        if (items.Count != itemIds.Length || items.Any(item => item.OrderId != order.Id))
        {
            throw new NotFoundException();
        }

        var vendorOrders = (await store.ListVendorOrdersAsync(order.Id, cancellationToken))
            .ToDictionary(vendorOrder => vendorOrder.Id);
        foreach (var item in items)
        {
            if (item.Status != OrderItemStatus.Ordered
                || !vendorOrders.TryGetValue(item.VendorOrderId, out var vendorOrder)
                || vendorOrder.Status is not (VendorOrderStatus.Delivered or VendorOrderStatus.Completed))
            {
                throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
            }
        }

        string addressSnapshot;
        if (request.AddressId is { } addressId)
        {
            var address = await store.FindOwnedAddressAsync(caller.UserId, addressId, cancellationToken)
                ?? throw new NotFoundException();
            addressSnapshot = InstallationJson.AddressFrom(address);
        }
        else
        {
            addressSnapshot = InstallationJson.AddressFrom(request.Address!);
        }

        var (governorate, city) = InstallationJson.AddressLocation(addressSnapshot);
        if (string.IsNullOrWhiteSpace(governorate) || string.IsNullOrWhiteSpace(city))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (!await store.AreaHasInstallationServiceAsync(governorate, city, cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.AreaNotCovered);
        }

        var providers = await store.ListCoveringProvidersAsync(governorate, city, cancellationToken);
        if (providers.Count == 0)
        {
            throw new BusinessRuleException(ErrorCodes.ProviderNotAvailable)
            {
                Detail = $"{city}, {governorate}",
            };
        }

        var number = await store.NextSequenceAsync("installation_request_numbers", cancellationToken);
        var requestNumber = "IR-" + now.Year.ToString("D4", System.Globalization.CultureInfo.InvariantCulture)
            + "-" + number.ToString("D6", System.Globalization.CultureInfo.InvariantCulture);

        var summary = string.Join(", ", items
            .Select(item => $"{item.ProductNameEn} {item.VariantNameEn}".Trim())
            .Distinct(StringComparer.Ordinal));
        if (summary.Length > 500) summary = summary[..500];

        var vendorOrderId = items.Select(item => item.VendorOrderId).Distinct().Count() == 1
            ? items[0].VendorOrderId
            : (Guid?)null;

        var entity = InstallationRequest.Create(
            requestNumber,
            order.Id,
            vendorOrderId,
            caller.UserId,
            addressSnapshot,
            InstallationJson.SerializeGuids(itemIds),
            openKey,
            summary,
            InstallationJson.SerializeWindows(windows),
            request.Contact.Name!,
            request.Contact.Phone!,
            request.Notes,
            request.AccessNotes,
            windows[0].Date,
            now);

        await store.AddRequestAsync(entity, cancellationToken);
        await store.AddAuditAsync(
            AuditLog.Record(
                "InstallationRequested",
                nameof(InstallationRequest),
                entity.Id.ToString(),
                now,
                caller.UserId,
                actorRole: "Customer",
                data: InstallationRules.StatusData(entity.Status)),
            cancellationToken);

        foreach (var adminId in await store.ListAdminUserIdsAsync(cancellationToken))
        {
            await store.AddNotificationAsync(
                Notification.Create(
                    adminId,
                    "InstallationRequested",
                    "طلب تركيب جديد",
                    "New installation request",
                    $"طلب تركيب جديد {entity.RequestNumber}",
                    $"New installation request {entity.RequestNumber}",
                    now,
                    link: "/admin/installations/" + entity.Id),
                cancellationToken);
        }

        await store.SaveChangesAsync(cancellationToken);
        var detail = await InstallationDetailBuilder.BuildAsync(
            store, files, entity, true, false, null, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new InstallationCreateResult(detail, true);
    }

}

public sealed record ListInstallationsQuery(
    IReadOnlyList<string>? Statuses,
    DateTimeOffset? CreatedFrom,
    DateTimeOffset? CreatedTo,
    string? Sort,
    int PageIndex,
    int PageSize) : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<InstallationSummaryDto>>;

public sealed class ListInstallationsHandler(IInstallationStore store, ICallerContextAccessor callers)
    : IRequestHandler<ListInstallationsQuery, PaginatedResponse<InstallationSummaryDto>>
{
    private static readonly string[] ValidSorts = ["requestedAt", "appointment.scheduledAt", "status"];

    public async Task<PaginatedResponse<InstallationSummaryDto>> Handle(
        ListInstallationsQuery request,
        CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.InstallationRead)) throw new ForbiddenException();
        if (request.PageIndex < 1 || request.PageSize is < 1 or > 100)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (request.CreatedFrom is { } from && request.CreatedTo is { } to && from > to)
        {
            throw new BusinessRuleException(ErrorCodes.InvalidFilter);
        }

        var statuses = NormalizeStatuses(request.Statuses);
        var sort = NormalizeSort(request.Sort, ValidSorts);
        var (items, total) = await store.ListCustomerRequestsAsync(
            caller.UserId,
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

    internal static IReadOnlyCollection<string> NormalizeStatuses(IReadOnlyList<string>? values)
    {
        var statuses = (values ?? [])
            .SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var result = new List<string>(statuses.Length);
        foreach (var status in statuses)
        {
            if (!Enum.TryParse<InstallationRequestStatus>(status, true, out var parsed))
            {
                throw new BusinessRuleException(ErrorCodes.InvalidFilter);
            }

            result.Add(parsed.ToString());
        }

        return result;
    }

    internal static string NormalizeSort(string? sort, IReadOnlyCollection<string> validSorts)
    {
        var value = string.IsNullOrWhiteSpace(sort) ? "-requestedAt" : sort.Trim();
        var field = value.StartsWith('-') ? value[1..] : value;
        if (!validSorts.Contains(field, StringComparer.Ordinal))
        {
            throw new BusinessRuleException(ErrorCodes.InvalidSort);
        }

        return value;
    }
}

public sealed record GetInstallationQuery(Guid Id) : IRequireAuthenticatedCaller, IRequest<InstallationDetailDto>;

public sealed class GetInstallationHandler(
    IInstallationStore store,
    IFileAssetStore files,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<GetInstallationQuery, InstallationDetailDto>
{
    public async Task<InstallationDetailDto> Handle(GetInstallationQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        var isAdmin = caller.Has(Permissions.AdminInstallationsRead) || caller.Has(Permissions.AdminInstallationsManage);
        var canRead = caller.Has(Permissions.InstallationRead)
            || caller.Has(Permissions.ProviderInstallationRead)
            || isAdmin;
        if (!canRead) throw new ForbiddenException();

        var provider = caller.Has(Permissions.ProviderInstallationRead) || caller.Has(Permissions.ProviderInstallationWrite)
            ? await store.FindProviderByUserIdAsync(caller.UserId, cancellationToken)
            : null;
        var row = await store.FindRequestAsync(request.Id, cancellationToken);
        if (row is null) throw new NotFoundException();

        var owns = row.CustomerUserId == caller.UserId;
        var assignedProvider = provider is not null && row.ServiceProviderId == provider.Id;
        var assignedVendor = false;
        if (!isAdmin && !owns && !assignedProvider
            && row.VendorOrderId is { } vendorOrderId
            && row.OrderId is { } orderId
            && caller.ActiveCompanyId is { } companyId
            && caller.Has(Permissions.VendorCatalogRead))
        {
            var vendorOrders = await store.ListVendorOrdersAsync(orderId, cancellationToken);
            assignedVendor = vendorOrders.Any(vendorOrder =>
                vendorOrder.Id == vendorOrderId && vendorOrder.CompanyId == companyId);
        }

        if (!isAdmin && !owns && !assignedProvider && !assignedVendor)
        {
            throw new NotFoundException();
        }

        return await InstallationDetailBuilder.BuildAsync(
            store,
            files,
            row,
            owns,
            isAdmin,
            assignedProvider ? provider!.Id : null,
            clock.GetUtcNow(),
            cancellationToken);
    }

}

public sealed record RescheduleInstallationCommand(
    Guid Id,
    IReadOnlyList<PreferredWindowInput>? PreferredWindows,
    string? Reason) : IRequireAuthenticatedCaller, IRequest<InstallationDetailDto>;

public sealed class RescheduleInstallationHandler(
    IInstallationStore store,
    IFileAssetStore files,
    IInstallationSettings settings,
    ICallerContextAccessor callers) : IRequestHandler<RescheduleInstallationCommand, InstallationDetailDto>
{
    public async Task<InstallationDetailDto> Handle(RescheduleInstallationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        var isAdmin = caller.Has(Permissions.AdminInstallationsManage);
        var provider = caller.Has(Permissions.ProviderInstallationWrite) || caller.Has(Permissions.ProviderInstallationRead)
            ? await store.FindProviderByUserIdAsync(caller.UserId, cancellationToken)
            : null;
        if (!caller.Has(Permissions.InstallationWrite) && !isAdmin && !caller.Has(Permissions.ProviderInstallationWrite))
        {
            throw new ForbiddenException();
        }

        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 1000)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        InstallationRules.ValidateWindows(request.PreferredWindows, settings);
        var windows = request.PreferredWindows!;

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var row = await store.LockRequestAsync(request.Id, cancellationToken);
        if (row is null) throw new NotFoundException();
        var now = await store.GetTransactionNowAsync(cancellationToken);

        var owns = row.CustomerUserId == caller.UserId;
        var assignedProvider = provider is not null && row.ServiceProviderId == provider.Id;
        if (!isAdmin && !owns && !assignedProvider)
        {
            throw new NotFoundException();
        }

        if (row.Status is InstallationRequestStatus.Completed or InstallationRequestStatus.Cancelled)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var latest = await store.FindLatestAppointmentAsync(row.Id, cancellationToken);
        if (latest is null
            || latest.Status is InstallationAppointmentStatus.Cancelled
                or InstallationAppointmentStatus.Rescheduled
                or InstallationAppointmentStatus.Completed)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var firstStart = windows[0].StartUtc;
        var firstEnd = windows[0].EndUtc;
        if (latest.Status == InstallationAppointmentStatus.Requested
            && latest.ScheduledStart == firstStart
            && latest.ScheduledEnd == firstEnd
            && now - latest.CreatedAt <= TimeSpan.FromSeconds(settings.DuplicateRescheduleWindowSeconds))
        {
            throw new BusinessRuleException(ErrorCodes.Conflict) { Detail = latest.Id.ToString() };
        }

        var providerId = row.ServiceProviderId ?? latest.ServiceProviderId;
        if (providerId == Guid.Empty)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        await store.AcquireProviderScheduleLockAsync(providerId, cancellationToken);
        PreferredWindowInput? selected = null;
        foreach (var window in windows)
        {
            var overlapping = await store.CountOverlappingAppointmentsAsync(
                providerId,
                window.StartUtc,
                window.EndUtc,
                latest.Id,
                cancellationToken);
            if (overlapping < settings.SlotCapacityPerWindow)
            {
                selected = window;
                break;
            }
        }

        if (selected is null)
        {
            throw new BusinessRuleException(ErrorCodes.AppointmentSlotUnavailable);
        }

        if (latest.Status != InstallationAppointmentStatus.Failed)
        {
            latest.MarkRescheduled(request.Reason, now);
        }

        row.ReturnToAssignedForReschedule(now);
        var appointment = InstallationAppointment.Create(
            row.Id,
            providerId,
            selected.StartUtc,
            selected.EndUtc,
            InstallationAppointmentStatus.Requested,
            now,
            latest.Id,
            reason: request.Reason);

        await store.AddAppointmentAsync(appointment, cancellationToken);
        await store.AddAuditAsync(
            AuditLog.Record(
                "InstallationRescheduled",
                nameof(InstallationRequest),
                row.Id.ToString(),
                now,
                caller.UserId,
                actorRole: isAdmin ? "Admin" : assignedProvider ? "Provider" : "Customer",
                data: InstallationRules.StatusData(row.Status, request.Reason)),
            cancellationToken);

        await store.AddNotificationAsync(
            Notification.Create(
                row.CustomerUserId,
                "InstallationRescheduled",
                "تمت إعادة جدولة التركيب",
                "Installation rescheduled",
                $"تمت إعادة جدولة طلب التركيب {row.RequestNumber}",
                $"Installation request {row.RequestNumber} was rescheduled.",
                now,
                link: "/installations/" + row.Id),
            cancellationToken);

        if (row.ServiceProviderId is { } assignedProviderId)
        {
            var assigned = await store.FindProviderAsync(assignedProviderId, cancellationToken);
            if (assigned?.UserId is { } providerUserId && providerUserId != caller.UserId)
            {
                await store.AddNotificationAsync(
                    Notification.Create(
                        providerUserId,
                        "InstallationRescheduled",
                        "تمت إعادة جدولة التركيب",
                        "Installation rescheduled",
                        $"تمت إعادة جدولة طلب التركيب {row.RequestNumber}",
                        $"Installation request {row.RequestNumber} was rescheduled.",
                        now,
                        link: "/provider/installations/" + row.Id),
                    cancellationToken);
            }
        }

        await store.SaveChangesAsync(cancellationToken);
        var detail = await InstallationDetailBuilder.BuildAsync(
            store,
            files,
            row,
            owns,
            isAdmin,
            assignedProvider ? provider!.Id : null,
            now,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return detail;
    }

}

public sealed record ConfirmInstallationCommand(
    Guid Id,
    bool Satisfied,
    int? Rating,
    string? Comment,
    Guid? SignatureFileAssetId,
    IReadOnlyList<Guid>? Photos) : IRequireAuthenticatedCaller, IRequest<InstallationDetailDto>;

public sealed class ConfirmInstallationHandler(
    IInstallationStore store,
    IFileAssetStore files,
    ICallerContextAccessor callers) : IRequestHandler<ConfirmInstallationCommand, InstallationDetailDto>
{
    public async Task<InstallationDetailDto> Handle(ConfirmInstallationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        var isAdmin = caller.Has(Permissions.AdminInstallationsManage);
        if (!caller.Has(Permissions.InstallationWrite) && !isAdmin) throw new ForbiddenException();
        if (request.Rating is < 1 or > 5) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (request.Comment is { Length: > 2000 }) throw new BusinessRuleException(ErrorCodes.ValidationError);

        var photoIds = (request.Photos ?? []).Distinct().ToArray();

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var row = await store.LockRequestAsync(request.Id, cancellationToken);
        if (row is null) throw new NotFoundException();
        var now = await store.GetTransactionNowAsync(cancellationToken);
        var owns = row.CustomerUserId == caller.UserId;
        if (!isAdmin && !owns) throw new NotFoundException();

        if (row.Status == InstallationRequestStatus.Completed)
        {
            if (!request.Satisfied)
            {
                throw new BusinessRuleException(ErrorCodes.Conflict);
            }

            var already = await InstallationDetailBuilder.BuildAsync(
                store, files, row, owns, isAdmin, null, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return already;
        }

        if (row.Status is not (InstallationRequestStatus.InProgress or InstallationRequestStatus.Scheduled))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var latest = await store.FindLatestAppointmentAsync(row.Id, cancellationToken);
        if (latest is null || latest.EvidenceFileId is null)
        {
            throw new BusinessRuleException(ErrorCodes.InstallationCompletionEvidenceRequired);
        }

        if (request.SignatureFileAssetId is { } signatureId)
        {
            var signature = await files.FindOwnedAsync(signatureId, row.CustomerUserId, cancellationToken);
            if (signature is null) throw new NotFoundException();
        }

        foreach (var photoId in photoIds)
        {
            var photo = await files.FindOwnedAsync(photoId, row.CustomerUserId, cancellationToken);
            if (photo is null) throw new NotFoundException();
        }

        if (request.Satisfied)
        {
            row.ConfirmByCustomer(
                true,
                request.Rating,
                request.Comment,
                request.SignatureFileAssetId,
                InstallationJson.SerializeGuids(photoIds),
                null,
                now);
            latest.CompleteByCustomer(now);

            if (request.Rating is { } rating && row.ServiceProviderId is { } providerId)
            {
                var provider = await store.FindProviderAsync(providerId, cancellationToken);
                provider?.RecordRating(rating, now);
            }

            await store.AddAuditAsync(
                AuditLog.Record(
                    "InstallationConfirmed",
                    nameof(InstallationRequest),
                    row.Id.ToString(),
                    now,
                    caller.UserId,
                    actorRole: isAdmin ? "Admin" : "Customer",
                    data: InstallationRules.StatusData(row.Status, request.Comment)),
                cancellationToken);

            if (row.ServiceProviderId is { } assignedProviderId)
            {
                var provider = await store.FindProviderAsync(assignedProviderId, cancellationToken);
                if (provider?.UserId is { } providerUserId)
                {
                    await store.AddNotificationAsync(
                        Notification.Create(
                            providerUserId,
                            "InstallationConfirmed",
                            "تم تأكيد التركيب",
                            "Installation confirmed",
                            $"تم تأكيد طلب التركيب {row.RequestNumber}",
                            $"Installation request {row.RequestNumber} was confirmed by the customer.",
                            now),
                        cancellationToken);
                }
            }
        }
        else
        {
            var reason = string.IsNullOrWhiteSpace(request.Comment)
                ? "Customer reported dissatisfaction."
                : request.Comment.Trim();
            row.ConfirmByCustomer(
                false,
                request.Rating,
                request.Comment,
                request.SignatureFileAssetId,
                InstallationJson.SerializeGuids(photoIds),
                reason,
                now);
            latest.MarkFailed(reason, now);

            await store.AddAuditAsync(
                AuditLog.Record(
                    "InstallationFailed",
                    nameof(InstallationRequest),
                    row.Id.ToString(),
                    now,
                    caller.UserId,
                    actorRole: isAdmin ? "Admin" : "Customer",
                    data: InstallationRules.StatusData(row.Status, reason)),
                cancellationToken);

            foreach (var adminId in await store.ListAdminUserIdsAsync(cancellationToken))
            {
                await store.AddNotificationAsync(
                    Notification.Create(
                        adminId,
                        "InstallationFailed",
                        "فشل تأكيد التركيب",
                        "Installation reported failed",
                        $"أبلغ العميل عن فشل التركيب {row.RequestNumber}: {reason}",
                        $"Customer reported installation {row.RequestNumber} as failed: {reason}",
                        now,
                        link: "/admin/installations/" + row.Id),
                    cancellationToken);
            }
        }

        await store.SaveChangesAsync(cancellationToken);
        var detail = await InstallationDetailBuilder.BuildAsync(
            store,
            files,
            row,
            owns,
            isAdmin,
            null,
            now,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return detail;
    }

}
