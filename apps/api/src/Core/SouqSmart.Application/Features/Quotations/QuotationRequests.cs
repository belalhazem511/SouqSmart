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

namespace SouqSmart.Application.Features.Quotations;

/// <summary>Builds the customer/admin view of a request from the current rows.</summary>
internal static class QuotationDetailBuilder
{
    public static async Task<QuotationDetailDto> BuildAsync(
        IQuotationStore store,
        QuotationRequest request,
        bool viewerOwnsRequest,
        bool viewerIsAdmin,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var rooms = await store.ListRoomsAsync(request.Id, cancellationToken);
        var items = rooms.Count == 0
            ? []
            : await store.ListItemsAsync(rooms.Select(room => room.Id).ToArray(), cancellationToken);
        var roomTypes = (await store.ListRoomTypesAsync(activeOnly: false, cancellationToken)).ToDictionary(row => row.Id);
        var propertyType = await store.FindPropertyTypeAsync(request.PropertyTypeId, cancellationToken);
        var recipients = await store.ListRecipientsAsync(request.Id, cancellationToken);
        var offers = (await store.ListOffersForRequestAsync(request.Id, cancellationToken))
            .Where(offer => offer.Status != QuotationOfferStatus.Draft)
            .OrderByDescending(offer => offer.SubmittedAt ?? offer.CreatedAt)
            .ThenByDescending(offer => offer.Version)
            .ToArray();

        var latestVersionByCompany = offers
            .GroupBy(offer => offer.CompanyId)
            .ToDictionary(group => group.Key, group => group.Max(offer => offer.Version));

        var companyCache = new Dictionary<Guid, QuotationCompanyDto>();
        var offerSummaries = new List<QuotationOfferSummaryDto>();
        foreach (var offer in offers)
        {
            if (!companyCache.TryGetValue(offer.CompanyId, out var company))
            {
                company = QuotationMapping.ToCompany(await store.FindCompanyAsync(offer.CompanyId, cancellationToken), offer.CompanyId);
                companyCache[offer.CompanyId] = company;
            }

            offerSummaries.Add(QuotationMapping.ToOfferSummary(
                offer, company, latestVersionByCompany[offer.CompanyId] == offer.Version));
        }

        var roomDtos = rooms.Select(room =>
        {
            roomTypes.TryGetValue(room.RoomTypeId, out var roomType);
            return new QuotationRoomDto(
                room.Id,
                room.RoomTypeId,
                roomType?.Slug ?? string.Empty,
                roomType?.NameAr ?? string.Empty,
                roomType?.NameEn ?? string.Empty,
                room.LabelAr,
                room.LabelEn,
                room.Quantity,
                room.Notes,
                items.Where(item => item.QuotationRoomId == room.Id).Select(item => new QuotationRoomItemDto(
                    item.Id,
                    item.ProductVariantId,
                    item.CategoryId,
                    item.DescriptionAr,
                    item.DescriptionEn,
                    item.Quantity,
                    item.Notes)).ToArray());
        }).ToArray();

        var summary = QuotationMapping.ToSummary(
            request,
            propertyType?.NameEn ?? string.Empty,
            rooms.Count,
            items.Count,
            offers.Count(offer => offer.Status is not (QuotationOfferStatus.Declined
                or QuotationOfferStatus.Withdrawn
                or QuotationOfferStatus.Expired
                or QuotationOfferStatus.Superseded)));

        var isDraft = request.Status == QuotationRequestStatus.Draft;
        var isOpenForAccept = request.Status is QuotationRequestStatus.Open or QuotationRequestStatus.OffersReceived;
        var canCancel = request.Status is QuotationRequestStatus.Draft or QuotationRequestStatus.Submitted
            or QuotationRequestStatus.Open or QuotationRequestStatus.OffersReceived;
        var hasAcceptableOffer = offerSummaries.Any(offer =>
            offer.Status is nameof(QuotationOfferStatus.Submitted) or nameof(QuotationOfferStatus.Viewed)
            && offer.IsLatest);

        return new QuotationDetailDto(
            summary,
            propertyType is null
                ? new QuotationPropertyTypeDto(request.PropertyTypeId, string.Empty, string.Empty, string.Empty, null, 0)
                : QuotationMapping.ToPropertyType(propertyType),
            QuotationMapping.ParseAddress(request.AddressSnapshot),
            roomDtos,
            offerSummaries,
            recipients.Count,
            request.Description,
            request.PreferredStartDate,
            request.BudgetMin is null && request.BudgetMax is null
                ? null
                : new QuotationBudgetDto(request.BudgetMin, request.BudgetMax),
            request.PreferredContactPhone is null && request.PreferredContactEmail is null
                ? null
                : new QuotationContactDto(request.PreferredContactPhone, request.PreferredContactEmail),
            CanEdit: viewerOwnsRequest && isDraft,
            CanSubmit: viewerOwnsRequest && isDraft,
            CanCancel: canCancel && (viewerOwnsRequest || viewerIsAdmin),
            CanAccept: viewerOwnsRequest && isOpenForAccept && now < request.ExpiresAt && hasAcceptableOffer);
    }
}

internal static class QuotationInputRules
{
    public static string AddressSnapshot(QuotationAddressInput address) =>
        JsonSerializer.Serialize(new
        {
            governorateId = address.GovernorateId.Trim(),
            cityId = address.CityId.Trim(),
            line1 = address.Line1.Trim(),
            building = address.Building,
            floor = address.Floor,
            apartment = address.Apartment,
            notes = address.Notes,
        });

    public static void ValidateAddress(QuotationAddressInput? address)
    {
        if (address is null
            || string.IsNullOrWhiteSpace(address.GovernorateId)
            || string.IsNullOrWhiteSpace(address.CityId)
            || string.IsNullOrWhiteSpace(address.Line1))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }
    }

    public static async Task ValidateRoomsAsync(
        IQuotationStore store,
        IReadOnlyList<QuotationRoomInput>? rooms,
        CancellationToken cancellationToken)
    {
        if (rooms is null || rooms.Count == 0) throw new BusinessRuleException(ErrorCodes.ValidationError);

        foreach (var room in rooms)
        {
            if (room.Items is null || room.Items.Count == 0) throw new BusinessRuleException(ErrorCodes.ValidationError);

            var roomType = await store.FindRoomTypeAsync(room.RoomTypeId, cancellationToken);
            if (roomType is null || !roomType.IsActive) throw new BusinessRuleException(ErrorCodes.ValidationError);

            foreach (var item in room.Items)
            {
                if (string.IsNullOrWhiteSpace(item.DescriptionAr) || string.IsNullOrWhiteSpace(item.DescriptionEn)
                    || item.Quantity < 1)
                {
                    throw new BusinessRuleException(ErrorCodes.ValidationError);
                }

                if (item.CategoryId is null && item.ProductVariantId is null)
                {
                    throw new BusinessRuleException(ErrorCodes.ValidationError);
                }

                if (item.CategoryId is { } categoryId
                    && !await store.CategoryExistsAsync(categoryId, cancellationToken))
                {
                    throw new BusinessRuleException(ErrorCodes.ValidationError);
                }

                if (item.ProductVariantId is { } variantId
                    && !await store.VariantExistsAsync(variantId, cancellationToken))
                {
                    throw new BusinessRuleException(ErrorCodes.ValidationError);
                }
            }
        }
    }

    public static int ResolveExpiryDays(IQuotationSettings settings, int? requested)
    {
        var max = settings.MaxExpiresInDays;
        var days = requested ?? Math.Min(settings.DefaultExpiresInDays, max);
        if (days < 1 || days > max) throw new BusinessRuleException(ErrorCodes.ValidationError);
        return days;
    }

    public static void ValidateBudget(QuotationBudgetInput? budget)
    {
        if (budget is null) return;
        if (budget.Min is < 0m || budget.Max is < 0m
            || (budget.Min is { } min && budget.Max is { } max && max < min))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }
    }

    public static string HashKey(string key) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key))).ToLowerInvariant();
}

// ---------------------------------------------------------------------------------------------
// Create a draft
// ---------------------------------------------------------------------------------------------

public sealed record CreateQuotationCommand(
    Guid PropertyTypeId,
    QuotationAddressInput Address,
    IReadOnlyList<QuotationRoomInput> Rooms,
    QuotationBudgetInput? BudgetRange,
    QuotationContactInput? PreferredContact,
    int? ExpiresInDays,
    string? Description,
    DateOnly? PreferredStartDate,
    string? IdempotencyKey) : IRequireAuthenticatedCaller, IRequest<QuotationDetailDto>;

public sealed class CreateQuotationHandler(
    IQuotationStore store,
    IIdentityStore identity,
    IQuotationSettings settings,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<CreateQuotationCommand, QuotationDetailDto>
{
    public async Task<QuotationDetailDto> Handle(CreateQuotationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.QuotationWrite)) throw new ForbiddenException();

        var now = clock.GetUtcNow();
        var propertyType = await store.FindPropertyTypeAsync(request.PropertyTypeId, cancellationToken);
        if (propertyType is null || !propertyType.IsActive) throw new BusinessRuleException(ErrorCodes.ValidationError);

        QuotationInputRules.ValidateAddress(request.Address);
        QuotationInputRules.ValidateBudget(request.BudgetRange);
        await QuotationInputRules.ValidateRoomsAsync(store, request.Rooms, cancellationToken);
        var days = QuotationInputRules.ResolveExpiryDays(settings, request.ExpiresInDays);

        var key = request.IdempotencyKey?.Trim();
        var hasKey = !string.IsNullOrEmpty(key);
        var requestHash = hasKey
            ? QuotationInputRules.HashKey(JsonSerializer.Serialize(request with { IdempotencyKey = null }))
            : string.Empty;

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var keyHash = hasKey ? QuotationInputRules.HashKey(key!) : string.Empty;
        if (hasKey)
        {
            await store.AcquireIdempotencyLockAsync("quotation.create", keyHash, cancellationToken);
            var existing = await store.FindIdempotencyAsync("quotation.create", keyHash, cancellationToken);
            if (existing is not null)
            {
                if (existing.RequestHash != requestHash) throw new BusinessRuleException(ErrorCodes.IdempotencyKeyReused);
                if (existing.Status == IdempotencyStatus.Completed && existing.ResponseBody is not null)
                {
                    return JsonSerializer.Deserialize<QuotationDetailDto>(existing.ResponseBody)!;
                }

                throw new BusinessRuleException(ErrorCodes.IdempotencyInProgress);
            }
        }

        IdempotencyRecord? record = null;
        if (hasKey)
        {
            record = IdempotencyRecord.Create("quotation.create", keyHash, requestHash, TimeSpan.FromHours(24), now);
            await store.AddIdempotencyAsync(record, cancellationToken);
            await store.SaveChangesAsync(cancellationToken);
        }

        var businessProfile = await identity.FindBusinessProfileAsync(caller.UserId, cancellationToken);
        var number = await store.NextSequenceAsync("quotation_numbers", cancellationToken);
        var requestNumber = "QR-" + now.Year + "-" + number.ToString("D6");

        var snapshot = QuotationInputRules.AddressSnapshot(request.Address);
        var entity = QuotationRequest.CreateDraft(
            requestNumber,
            caller.UserId,
            businessProfile?.Id,
            request.PropertyTypeId,
            request.Address.GovernorateId,
            request.Address.CityId,
            snapshot,
            request.Description,
            request.PreferredStartDate,
            request.BudgetRange?.Min,
            request.BudgetRange?.Max,
            request.PreferredContact?.Phone,
            request.PreferredContact?.Email,
            now.AddDays(days),
            now);

        var rooms = new List<QuotationRoom>();
        var items = new List<QuotationItem>();
        foreach (var roomInput in request.Rooms)
        {
            var room = QuotationRoom.Create(entity.Id, roomInput.RoomTypeId, roomInput.NameAr, roomInput.NameEn, 1, null, now);
            rooms.Add(room);
            foreach (var itemInput in roomInput.Items)
            {
                items.Add(QuotationItem.Create(
                    room.Id,
                    itemInput.ProductVariantId,
                    itemInput.CategoryId,
                    null,
                    itemInput.DescriptionAr,
                    itemInput.DescriptionEn,
                    itemInput.Quantity,
                    itemInput.Notes,
                    now));
            }
        }

        await store.AddRequestAsync(entity, rooms, items, cancellationToken);
        await store.AddAuditAsync(
            AuditLog.Record("QuotationCreated", nameof(QuotationRequest), entity.Id.ToString(), now, caller.UserId),
            cancellationToken);
        await store.SaveChangesAsync(cancellationToken);

        var detail = await QuotationDetailBuilder.BuildAsync(store, entity, true, false, now, cancellationToken);

        if (record is not null)
        {
            record.Complete(201, JsonSerializer.Serialize(detail), nameof(QuotationRequest), entity.Id, now);
            await store.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return detail;
    }
}

// ---------------------------------------------------------------------------------------------
// List own requests
// ---------------------------------------------------------------------------------------------

public sealed record ListQuotationsQuery(
    IReadOnlyList<string>? Statuses,
    DateTimeOffset? CreatedFrom,
    DateTimeOffset? CreatedTo,
    string? Sort,
    int PageIndex,
    int PageSize) : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<QuotationSummaryDto>>;

public sealed class ListQuotationsHandler(IQuotationStore store, ICallerContextAccessor callers)
    : IRequestHandler<ListQuotationsQuery, PaginatedResponse<QuotationSummaryDto>>
{
    private static readonly string[] ValidSorts = ["createdAt", "expiresAt", "status"];

    public async Task<PaginatedResponse<QuotationSummaryDto>> Handle(ListQuotationsQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.QuotationRead)) throw new ForbiddenException();
        if (request.PageIndex < 1 || request.PageSize is < 1 or > 100) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (request.CreatedFrom is { } from && request.CreatedTo is { } to && from > to)
        {
            throw new BusinessRuleException(ErrorCodes.InvalidFilter);
        }

        var statuses = (request.Statuses ?? [])
            .SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (var status in statuses)
        {
            if (!Enum.TryParse<QuotationRequestStatus>(status, true, out _))
            {
                throw new BusinessRuleException(ErrorCodes.InvalidFilter);
            }
        }

        var sort = string.IsNullOrWhiteSpace(request.Sort) ? "-createdAt" : request.Sort.Trim();
        var sortField = sort.StartsWith('-') ? sort[1..] : sort;
        if (!ValidSorts.Contains(sortField, StringComparer.Ordinal))
        {
            throw new BusinessRuleException(ErrorCodes.InvalidSort);
        }

        var (items, total) = await store.ListCustomerRequestsAsync(
            caller.UserId,
            statuses,
            request.CreatedFrom,
            request.CreatedTo,
            sort,
            request.PageIndex,
            request.PageSize,
            cancellationToken);

        var propertyTypes = (await store.ListPropertyTypesAsync(false, cancellationToken)).ToDictionary(type => type.Id);
        var data = items.Select(item => QuotationMapping.ToSummary(
            item.Request,
            propertyTypes.TryGetValue(item.Request.PropertyTypeId, out var type) ? type.NameEn : string.Empty,
            item.RoomCount,
            item.ItemCount,
            item.OfferCount)).ToArray();

        return new PaginatedResponse<QuotationSummaryDto>(request.PageIndex, request.PageSize, total, data);
    }
}

// ---------------------------------------------------------------------------------------------
// Get one request
// ---------------------------------------------------------------------------------------------

public sealed record QuotationDraftResult(QuotationDetailDto Detail, uint Version);

public sealed record GetQuotationQuery(Guid Id) : IRequireAuthenticatedCaller, IRequest<QuotationDraftResult>;

public sealed class GetQuotationHandler(IQuotationStore store, ICallerContextAccessor callers, TimeProvider clock)
    : IRequestHandler<GetQuotationQuery, QuotationDraftResult>
{
    public async Task<QuotationDraftResult> Handle(GetQuotationQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.QuotationRead) && !caller.Has(Permissions.AdminQuotationsManage))
        {
            throw new ForbiddenException();
        }

        var isAdmin = caller.Has(Permissions.AdminQuotationsManage);
        var row = await store.FindRequestAsync(request.Id, cancellationToken);
        if (row is null || (!isAdmin && row.CustomerUserId != caller.UserId))
        {
            throw new NotFoundException(ErrorCodes.NotFound);
        }

        var detail = await QuotationDetailBuilder.BuildAsync(
            store, row, row.CustomerUserId == caller.UserId, isAdmin, clock.GetUtcNow(), cancellationToken);
        return new QuotationDraftResult(detail, row.Version);
    }
}

// ---------------------------------------------------------------------------------------------
// Edit a draft (If-Match required)
// ---------------------------------------------------------------------------------------------

public sealed record PatchQuotationCommand(
    Guid Id,
    Guid? PropertyTypeId,
    QuotationAddressInput? Address,
    IReadOnlyList<QuotationRoomInput>? Rooms,
    QuotationBudgetInput? BudgetRange,
    QuotationContactInput? PreferredContact,
    string? Description,
    DateOnly? PreferredStartDate,
    string? IfMatch) : IRequireAuthenticatedCaller, IRequest<QuotationDraftResult>;

public sealed class PatchQuotationHandler(
    IQuotationStore store,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<PatchQuotationCommand, QuotationDraftResult>
{
    public async Task<QuotationDraftResult> Handle(PatchQuotationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.QuotationWrite)) throw new ForbiddenException();
        if (string.IsNullOrWhiteSpace(request.IfMatch)) throw new BusinessRuleException(ErrorCodes.PreconditionRequired);

        var now = clock.GetUtcNow();
        await using var transaction = await store.BeginTransactionAsync(cancellationToken);

        var row = await store.FindOwnedRequestAsync(caller.UserId, request.Id, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        if (row.Status != QuotationRequestStatus.Draft) throw new BusinessRuleException(ErrorCodes.QuotationNotDraft);
        if (!QuotationEtag.Matches(request.IfMatch, row.Version)) throw new BusinessRuleException(ErrorCodes.ConcurrencyConflict);

        var propertyTypeId = request.PropertyTypeId ?? row.PropertyTypeId;
        if (request.PropertyTypeId is not null)
        {
            var type = await store.FindPropertyTypeAsync(propertyTypeId, cancellationToken);
            if (type is null || !type.IsActive) throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var governorate = row.Governorate;
        var city = row.City;
        var snapshot = row.AddressSnapshot;
        if (request.Address is not null)
        {
            QuotationInputRules.ValidateAddress(request.Address);
            governorate = request.Address.GovernorateId;
            city = request.Address.CityId;
            snapshot = QuotationInputRules.AddressSnapshot(request.Address);
        }

        QuotationInputRules.ValidateBudget(request.BudgetRange);
        if (request.Rooms is not null)
        {
            await QuotationInputRules.ValidateRoomsAsync(store, request.Rooms, cancellationToken);
        }

        row.UpdateDraft(
            propertyTypeId,
            governorate,
            city,
            snapshot,
            request.Description ?? row.Description,
            request.PreferredStartDate ?? row.PreferredStartDate,
            request.BudgetRange is null ? row.BudgetMin : request.BudgetRange.Min,
            request.BudgetRange is null ? row.BudgetMax : request.BudgetRange.Max,
            request.PreferredContact is null ? row.PreferredContactPhone : request.PreferredContact.Phone,
            request.PreferredContact is null ? row.PreferredContactEmail : request.PreferredContact.Email,
            now);

        if (request.Rooms is not null)
        {
            var rooms = new List<QuotationRoom>();
            var items = new List<QuotationItem>();
            foreach (var roomInput in request.Rooms)
            {
                var room = QuotationRoom.Create(row.Id, roomInput.RoomTypeId, roomInput.NameAr, roomInput.NameEn, 1, null, now);
                rooms.Add(room);
                foreach (var itemInput in roomInput.Items)
                {
                    items.Add(QuotationItem.Create(
                        room.Id,
                        itemInput.ProductVariantId,
                        itemInput.CategoryId,
                        null,
                        itemInput.DescriptionAr,
                        itemInput.DescriptionEn,
                        itemInput.Quantity,
                        itemInput.Notes,
                        now));
                }
            }

            await store.ReplaceRoomsAsync(row.Id, rooms, items, cancellationToken);
        }

        await store.AddAuditAsync(
            AuditLog.Record("QuotationUpdated", nameof(QuotationRequest), row.Id.ToString(), now, caller.UserId),
            cancellationToken);
        await store.SaveChangesAsync(cancellationToken);

        var detail = await QuotationDetailBuilder.BuildAsync(store, row, true, false, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new QuotationDraftResult(detail, row.Version);
    }
}

// ---------------------------------------------------------------------------------------------
// Submit (Draft → Submitted → Open synchronously; creates the recipient rows = read grant, INV-50)
// ---------------------------------------------------------------------------------------------

public sealed record SubmitQuotationCommand(
    Guid Id,
    IReadOnlyList<Guid>? CompanyIds,
    IReadOnlyList<Guid>? CategoryIds,
    int? ExpiresInDays,
    bool? AllowPartialOffers) : IRequireAuthenticatedCaller, IRequest<QuotationDetailDto>;

public sealed class SubmitQuotationHandler(
    IQuotationStore store,
    IQuotationSettings settings,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<SubmitQuotationCommand, QuotationDetailDto>
{
    public async Task<QuotationDetailDto> Handle(SubmitQuotationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.QuotationWrite)) throw new ForbiddenException();

        var now = clock.GetUtcNow();
        var days = QuotationInputRules.ResolveExpiryDays(settings, request.ExpiresInDays);

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);

        // RACE-07: submit locks the request row and re-reads status + ExpiresAt inside the transaction;
        // the expiry sweep takes the same lock, so no offer is ever submitted on an expired request.
        var row = await store.LockRequestAsync(request.Id, cancellationToken);
        if (row is null || row.CustomerUserId != caller.UserId) throw new NotFoundException(ErrorCodes.NotFound);

        if (row.Status is QuotationRequestStatus.Open or QuotationRequestStatus.OffersReceived)
        {
            // Idempotent while open: the same call answers the current state.
            var current = await QuotationDetailBuilder.BuildAsync(store, row, true, false, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return current;
        }

        if (row.Status is QuotationRequestStatus.Cancelled or QuotationRequestStatus.Expired
            or QuotationRequestStatus.Converted or QuotationRequestStatus.Closed)
        {
            throw new BusinessRuleException(ErrorCodes.QuotationExpired);
        }

        if (row.Status != QuotationRequestStatus.Draft) throw new BusinessRuleException(ErrorCodes.QuotationNotDraft);

        var rooms = await store.ListRoomsAsync(row.Id, cancellationToken);
        if (rooms.Count == 0) throw new BusinessRuleException(ErrorCodes.ValidationError);
        var items = await store.ListItemsAsync(rooms.Select(room => room.Id).ToArray(), cancellationToken);
        if (rooms.Any(room => items.All(item => item.QuotationRoomId != room.Id)))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var companyIds = new List<Guid>();
        if (request.CompanyIds is { Count: > 0 } explicitIds)
        {
            foreach (var companyId in explicitIds.Distinct())
            {
                var company = await store.FindCompanyAsync(companyId, cancellationToken)
                    ?? throw new NotFoundException(ErrorCodes.NotFound);
                if (company.Status != CompanyStatus.Approved)
                {
                    throw new BusinessRuleException(ErrorCodes.CompanyNotApproved);
                }

                companyIds.Add(companyId);
            }
        }
        else
        {
            var eligible = await store.ListEligibleCompaniesAsync(row.Governorate, row.City, cancellationToken);
            companyIds.AddRange(eligible.Select(company => company.Id));
        }

        if (companyIds.Count == 0) throw new BusinessRuleException(ErrorCodes.Conflict);

        var expiresAt = now.AddDays(days);
        row.Submit(expiresAt, now);

        await store.AddRecipientsAsync(
            companyIds.Select(companyId => QuotationRecipient.Invite(row.Id, companyId, now)).ToArray(),
            cancellationToken);
        row.Open(now);

        await store.AddAuditAsync(
            AuditLog.Record("QuotationSubmitted", nameof(QuotationRequest), row.Id.ToString(), now, caller.UserId),
            cancellationToken);
        await store.SaveChangesAsync(cancellationToken);

        var detail = await QuotationDetailBuilder.BuildAsync(store, row, true, false, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return detail;
    }
}

// ---------------------------------------------------------------------------------------------
// Cancel (customer own or admin; converted/expired are not cancellable)
// ---------------------------------------------------------------------------------------------

public sealed record CancelQuotationCommand(Guid Id, string? Reason) : IRequireAuthenticatedCaller, IRequest<QuotationDetailDto>;

public sealed class CancelQuotationHandler(
    IQuotationStore store,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<CancelQuotationCommand, QuotationDetailDto>
{
    public async Task<QuotationDetailDto> Handle(CancelQuotationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        var isAdmin = caller.Has(Permissions.AdminQuotationsManage);
        if (!caller.Has(Permissions.QuotationWrite) && !isAdmin) throw new ForbiddenException();

        var now = clock.GetUtcNow();
        await using var transaction = await store.BeginTransactionAsync(cancellationToken);

        var row = await store.LockRequestAsync(request.Id, cancellationToken);
        if (row is null || (!isAdmin && row.CustomerUserId != caller.UserId))
        {
            throw new NotFoundException(ErrorCodes.NotFound);
        }

        if (row.Status == QuotationRequestStatus.Cancelled)
        {
            var already = await QuotationDetailBuilder.BuildAsync(store, row, row.CustomerUserId == caller.UserId, isAdmin, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return already;
        }

        if (row.Status == QuotationRequestStatus.Converted)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        row.Cancel(now);
        await store.DeclineOpenOffersAsync(row.Id, now, cancellationToken);
        await store.AddAuditAsync(
            AuditLog.Record("QuotationCancelled", nameof(QuotationRequest), row.Id.ToString(), now, caller.UserId,
                data: request.Reason is null ? null : System.Text.Json.JsonSerializer.Serialize(new { reason = request.Reason })),
            cancellationToken);
        await store.SaveChangesAsync(cancellationToken);

        var detail = await QuotationDetailBuilder.BuildAsync(store, row, row.CustomerUserId == caller.UserId, isAdmin, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return detail;
    }
}

// ---------------------------------------------------------------------------------------------
// Public reference data (anonymous, cached publicly by the controller)
// ---------------------------------------------------------------------------------------------

public sealed record ListPropertyTypesQuery : IAnonymousRequest, IRequest<IReadOnlyList<QuotationPropertyTypeDto>>;

public sealed class ListPropertyTypesHandler(IQuotationStore store)
    : IRequestHandler<ListPropertyTypesQuery, IReadOnlyList<QuotationPropertyTypeDto>>
{
    public async Task<IReadOnlyList<QuotationPropertyTypeDto>> Handle(ListPropertyTypesQuery request, CancellationToken cancellationToken) =>
        (await store.ListPropertyTypesAsync(true, cancellationToken)).Select(QuotationMapping.ToPropertyType).ToArray();
}

public sealed record ListRoomTypesQuery(Guid? PropertyTypeId) : IAnonymousRequest, IRequest<IReadOnlyList<QuotationRoomTypeDto>>;

public sealed class ListRoomTypesHandler(IQuotationStore store)
    : IRequestHandler<ListRoomTypesQuery, IReadOnlyList<QuotationRoomTypeDto>>
{
    public async Task<IReadOnlyList<QuotationRoomTypeDto>> Handle(ListRoomTypesQuery request, CancellationToken cancellationToken)
    {
        if (request.PropertyTypeId is { } propertyTypeId)
        {
            var propertyType = await store.FindPropertyTypeAsync(propertyTypeId, cancellationToken);
            if (propertyType is null || !propertyType.IsActive)
            {
                throw new BusinessRuleException(ErrorCodes.InvalidFilter);
            }
        }

        return (await store.ListRoomTypesAsync(true, cancellationToken)).Select(QuotationMapping.ToRoomType).ToArray();
    }
}
