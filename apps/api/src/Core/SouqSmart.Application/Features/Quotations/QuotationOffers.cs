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

internal static class VendorQuoteSupport
{
    /// <summary>Vendor reads: any active member of the company (owner, manager, staff).</summary>
    public static async Task<(Guid CompanyId, QuotationRecipient Recipient, QuotationRequest Request)> RequireAssignedAsync(
        IQuotationStore store,
        ICallerContextAccessor callers,
        Guid requestId,
        bool forWriting,
        CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.VendorQuotationRead) && !caller.Has(Permissions.VendorQuotationWrite))
        {
            throw new ForbiddenException();
        }

        if (forWriting)
        {
            if (!caller.Has(Permissions.VendorQuotationWrite)) throw new ForbiddenException();
            if (caller.CompanyRole is not (CompanyMembershipRole.Owner or CompanyMembershipRole.Manager))
            {
                throw new ForbiddenException();
            }
        }

        var companyId = caller.RequireActiveCompanyId();
        var company = await store.FindCompanyAsync(companyId, cancellationToken);
        if (company is null) throw new ForbiddenException();

        if (forWriting)
        {
            if (company.Status != CompanyStatus.Approved) throw new BusinessRuleException(ErrorCodes.CompanyNotApproved);
            if (company.SellingPaused) throw new BusinessRuleException(ErrorCodes.SellingPaused);
        }

        // INV-50: the recipient row is the only read grant. Without it the request does not exist
        // for this company (404, never 403 — a 403 would confirm the id is real).
        var recipient = await store.FindRecipientAsync(requestId, companyId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        var request = await store.FindRequestAsync(requestId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        return (companyId, recipient, request);
    }
}

internal static class QuotationOfferRules
{
    /// <summary>Documented grace: an offer may stay valid at most seven days past the request expiry.</summary>
    public const int ValidUntilGraceDays = 7;

    public static async Task<List<QuotationOfferItem>> CreateItemsAsync(
        IQuotationStore store,
        IReadOnlyDictionary<Guid, QuotationItem> requestItems,
        Guid offerId,
        IReadOnlyList<QuotationOfferItemInput>? inputs,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (inputs is null || inputs.Count == 0) throw new BusinessRuleException(ErrorCodes.ValidationError);

        var result = new List<QuotationOfferItem>();
        foreach (var input in inputs)
        {
            if (input.QuotationItemId is not { } quotationItemId
                || !requestItems.TryGetValue(quotationItemId, out var requested))
            {
                throw new NotFoundException(ErrorCodes.NotFound);
            }

            if (input.Quantity < 1 || input.UnitPrice < 0m || input.WarrantyMonths is < 0)
            {
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            }

            if (input.ProductVariantId is { } explicitVariant
                && !await store.VariantExistsAsync(explicitVariant, cancellationToken))
            {
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            }

            // An offer line that does not name a variant inherits the variant of the request item it
            // prices, so accepting it reserves that stock instead of turning the line into a service.
            var variantId = input.ProductVariantId ?? requested.ProductVariantId;
            var descriptionAr = string.IsNullOrWhiteSpace(input.DescriptionAr) ? requested.DescriptionAr : input.DescriptionAr;
            var descriptionEn = string.IsNullOrWhiteSpace(input.DescriptionEn) ? requested.DescriptionEn : input.DescriptionEn;

            result.Add(QuotationOfferItem.Create(
                offerId,
                quotationItemId,
                variantId,
                descriptionAr,
                descriptionEn,
                input.Quantity,
                input.UnitPrice,
                input.WarrantyMonths,
                now));
        }

        return result;
    }

    public static List<QuotationOfferItemInput> ToInputs(IReadOnlyList<QuotationOfferItem> items) =>
        items.Select(item => new QuotationOfferItemInput(
            item.QuotationItemId,
            item.UnitPrice,
            item.Quantity,
            null,
            item.DescriptionAr,
            item.DescriptionEn,
            null,
            item.ProductVariantId,
            item.WarrantyMonths)).ToList();

    public static decimal SubtotalOf(IReadOnlyList<QuotationOfferItem> items) =>
        Math.Round(items.Sum(item => item.LineTotal), 2, MidpointRounding.AwayFromZero);

    public static void ValidateMoney(decimal discount, decimal shipping)
    {
        if (discount < 0m || shipping < 0m) throw new BusinessRuleException(ErrorCodes.ValidationError);
    }

    public static void ValidateValidUntil(QuotationRequest request, DateTimeOffset validUntil, DateTimeOffset now)
    {
        if (validUntil <= now) throw new BusinessRuleException(ErrorCodes.OfferValidityElapsed);
        if (validUntil > request.ExpiresAt.AddDays(ValidUntilGraceDays))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }
    }
}

// ---------------------------------------------------------------------------------------------
// Vendor: list assigned requests (INV-50)
// ---------------------------------------------------------------------------------------------

public sealed record ListVendorQuotationRequestsQuery(
    IReadOnlyList<string>? Statuses,
    Guid? CategoryId,
    string? CityId,
    bool? HasSubmittedOffer,
    DateTimeOffset? ExpiresBefore,
    string? Sort,
    int PageIndex,
    int PageSize) : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<VendorQuotationSummaryDto>>;

public sealed class ListVendorQuotationRequestsHandler(
    IQuotationStore store,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<ListVendorQuotationRequestsQuery, PaginatedResponse<VendorQuotationSummaryDto>>
{
    private static readonly string[] ValidSorts = ["expiresAt", "createdAt", "status"];

    public async Task<PaginatedResponse<VendorQuotationSummaryDto>> Handle(
        ListVendorQuotationRequestsQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.VendorQuotationRead) && !caller.Has(Permissions.VendorQuotationWrite))
        {
            throw new ForbiddenException();
        }

        var companyId = caller.RequireActiveCompanyId();
        if (request.PageIndex < 1 || request.PageSize is < 1 or > 100) throw new BusinessRuleException(ErrorCodes.ValidationError);

        var statuses = (request.Statuses ?? [])
            .SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        foreach (var status in statuses)
        {
            if (!Enum.TryParse<QuotationRequestStatus>(status, true, out _)) throw new BusinessRuleException(ErrorCodes.InvalidFilter);
        }

        var sort = string.IsNullOrWhiteSpace(request.Sort) ? "expiresAt" : request.Sort.Trim();
        var sortField = sort.StartsWith('-') ? sort[1..] : sort;
        if (!ValidSorts.Contains(sortField, StringComparer.Ordinal)) throw new BusinessRuleException(ErrorCodes.InvalidSort);

        var (items, total) = await store.ListVendorRequestsAsync(
            companyId,
            statuses,
            request.CategoryId,
            request.CityId,
            request.HasSubmittedOffer,
            request.ExpiresBefore,
            sort,
            request.PageIndex,
            request.PageSize,
            cancellationToken);

        var now = clock.GetUtcNow();
        var propertyTypes = (await store.ListPropertyTypesAsync(false, cancellationToken)).ToDictionary(type => type.Id);
        var data = items.Select(item => Map(
            item,
            propertyTypes.TryGetValue(item.Request.PropertyTypeId, out var type) ? type.NameEn : string.Empty,
            now)).ToArray();
        return new PaginatedResponse<VendorQuotationSummaryDto>(request.PageIndex, request.PageSize, total, data);
    }

    internal static VendorQuotationSummaryDto Map(VendorQuotationListItem item, string propertyType, DateTimeOffset now)
    {
        var request = item.Request;
        var myOffer = item.MyLatestOffer is { Status: not QuotationOfferStatus.Draft } offer
            ? new VendorOfferSummaryDto(offer.Id, offer.Version, offer.Status.ToString(), new QuotationMoneyDto(offer.TotalAmount, offer.Currency))
            : null;
        var canSubmit = request.Status is QuotationRequestStatus.Open or QuotationRequestStatus.OffersReceived
            && now < request.ExpiresAt;
        return new VendorQuotationSummaryDto(
            request.Id,
            request.RequestNumber,
            request.Status.ToString(),
            propertyType,
            request.City,
            item.RoomCount,
            item.ItemCount,
            request.CreatedAt,
            request.ExpiresAt,
            myOffer,
            canSubmit);
    }
}

// ---------------------------------------------------------------------------------------------
// Vendor: one assigned request (area only before acceptance, no competitor data)
// ---------------------------------------------------------------------------------------------

public sealed record GetVendorQuotationRequestQuery(Guid Id)
    : IRequireAuthenticatedCaller, IRequest<VendorQuotationDetailDto>;

public sealed class GetVendorQuotationRequestHandler(
    IQuotationStore store,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<GetVendorQuotationRequestQuery, VendorQuotationDetailDto>
{
    public async Task<VendorQuotationDetailDto> Handle(GetVendorQuotationRequestQuery request, CancellationToken cancellationToken)
    {
        var (companyId, _, row) = await VendorQuoteSupport.RequireAssignedAsync(
            store, callers, request.Id, forWriting: false, cancellationToken);
        var now = clock.GetUtcNow();
        var rooms = await store.ListRoomsAsync(row.Id, cancellationToken);
        var items = rooms.Count == 0 ? [] : await store.ListItemsAsync(rooms.Select(room => room.Id).ToArray(), cancellationToken);
        var roomTypes = (await store.ListRoomTypesAsync(false, cancellationToken)).ToDictionary(type => type.Id);
        var propertyType = await store.FindPropertyTypeAsync(row.PropertyTypeId, cancellationToken);
        var company = QuotationMapping.ToCompany(await store.FindCompanyAsync(companyId, cancellationToken), companyId);

        var offers = (await store.ListOffersForCompanyAsync(row.Id, companyId, cancellationToken)).ToArray();
        var offerItems = offers.Length == 0
            ? []
            : await store.ListOfferItemsForOffersAsync(offers.Select(offer => offer.Id).ToArray(), cancellationToken);
        var maxVersion = offers.Length == 0 ? 0 : offers.Max(offer => offer.Version);

        var offerDtos = offers
            .OrderByDescending(offer => offer.Version)
            .Select(offer => QuotationMapping.ToOfferDetail(
                offer,
                company,
                offer.Version == maxVersion,
                offerItems.Where(item => item.QuotationOfferId == offer.Id).ToArray()))
            .ToArray();

        var latest = offers.FirstOrDefault(offer => offer.Version == maxVersion);
        var allowedActions = new List<string>();
        if (row.Status is QuotationRequestStatus.Open or QuotationRequestStatus.OffersReceived && now < row.ExpiresAt)
        {
            if (latest is null) allowedActions.Add("createOffer");
            else if (latest.IsDraft) allowedActions.AddRange(["editOffer", "submitOffer"]);
            else if (latest.IsAcceptable) allowedActions.AddRange(["reviseOffer", "withdrawOffer"]);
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
                    item.Id, item.ProductVariantId, item.CategoryId, item.DescriptionAr, item.DescriptionEn, item.Quantity, item.Notes)).ToArray());
        }).ToArray();

        var summary = new VendorQuotationSummaryDto(
            row.Id,
            row.RequestNumber,
            row.Status.ToString(),
            propertyType?.NameEn ?? string.Empty,
            row.City,
            rooms.Count,
            items.Count,
            row.CreatedAt,
            row.ExpiresAt,
            latest is { Status: not QuotationOfferStatus.Draft } sent
                ? new VendorOfferSummaryDto(sent.Id, sent.Version, sent.Status.ToString(), new QuotationMoneyDto(sent.TotalAmount, sent.Currency))
                : null,
            allowedActions.Contains("createOffer"));

        return new VendorQuotationDetailDto(
            summary,
            QuotationMapping.ToVendorAddress(row),
            roomDtos,
            offerDtos,
            allowedActions);
    }
}

// ---------------------------------------------------------------------------------------------
// Vendor: create an offer (first version, or a new version on retry; draft retry updates draft)
// ---------------------------------------------------------------------------------------------

public sealed record CreateQuotationOfferCommand(
    Guid? QuotationRequestId,
    IReadOnlyList<QuotationOfferItemInput>? Items,
    decimal DiscountTotal,
    decimal ShippingTotal,
    int? DeliveryDays,
    bool? InstallationIncluded,
    DateTimeOffset? ValidUntil,
    string? NotesAr,
    string? NotesEn,
    bool Submit) : IRequireAuthenticatedCaller, IRequest<QuotationOfferWriteResult>;

public sealed class CreateQuotationOfferHandler(
    IQuotationStore store,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<CreateQuotationOfferCommand, QuotationOfferWriteResult>
{
    public async Task<QuotationOfferWriteResult> Handle(CreateQuotationOfferCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.VendorQuotationWrite)) throw new ForbiddenException();
        if (request.QuotationRequestId is not { } requestId || requestId == Guid.Empty)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (request.ValidUntil is not { } validUntil) throw new BusinessRuleException(ErrorCodes.ValidationError);
        QuotationOfferRules.ValidateMoney(request.DiscountTotal, request.ShippingTotal);
        if (request.DeliveryDays is < 0) throw new BusinessRuleException(ErrorCodes.ValidationError);

        var now = clock.GetUtcNow();
        await using var transaction = await store.BeginTransactionAsync(cancellationToken);

        // The request row lock serializes this write against accept, expiry and other revisions.
        var row = await store.LockRequestAsync(requestId, cancellationToken);
        var (companyId, recipient, req) = await VendorQuoteSupport.RequireAssignedAsync(
            store, callers, requestId, forWriting: true, cancellationToken);
        if (row is null) throw new NotFoundException(ErrorCodes.NotFound);

        if (now >= req.ExpiresAt || req.Status == QuotationRequestStatus.Expired)
        {
            throw new BusinessRuleException(ErrorCodes.QuotationExpired);
        }

        if (req.Status is not (QuotationRequestStatus.Open or QuotationRequestStatus.OffersReceived))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        QuotationOfferRules.ValidateValidUntil(req, validUntil, now);

        var requestItems = await LoadRequestItemsAsync(store, req.Id, cancellationToken);
        var latest = await store.FindLatestOfferAsync(req.Id, companyId, cancellationToken);
        var company = QuotationMapping.ToCompany(await store.FindCompanyAsync(companyId, cancellationToken), companyId);

        if (latest is { Status: QuotationOfferStatus.Draft })
        {
            var draft = await store.FindOfferAsync(latest.Id, cancellationToken)
                ?? throw new NotFoundException(ErrorCodes.NotFound);
            var items = await QuotationOfferRules.CreateItemsAsync(store, requestItems, draft.Id, request.Items, now, cancellationToken);
            var subtotal = QuotationOfferRules.SubtotalOf(items);
            draft.UpdateDraft(
                validUntil,
                request.DiscountTotal,
                request.ShippingTotal,
                request.NotesAr,
                request.NotesEn,
                request.DeliveryDays,
                request.InstallationIncluded,
                now);
            draft.SetLineTotal(subtotal, request.DiscountTotal, request.ShippingTotal, 0m, now);
            await store.ReplaceOfferItemsAsync(draft.Id, items, cancellationToken);

            if (request.Submit)
            {
                draft.Submit(now);
                recipient.MarkOfferSubmitted(now);
                req.MarkOffersReceived(now);
            }

            await store.AddAuditAsync(
                AuditLog.Record("QuotationOfferDraftUpdated", nameof(QuotationOffer), draft.Id.ToString(), now, callers.Caller!.UserId),
                cancellationToken);
            await store.SaveChangesAsync(cancellationToken);
            var saved = (await store.ListOffersForCompanyAsync(req.Id, companyId, cancellationToken))
                .Single(offer => offer.Id == draft.Id);
            var detail = QuotationMapping.ToOfferDetail(saved, company, true, items);
            await transaction.CommitAsync(cancellationToken);
            return new QuotationOfferWriteResult(detail, saved.VersionToken);
        }

        var maxVersion = await store.MaxOfferVersionAsync(req.Id, companyId, cancellationToken);
        var version = maxVersion + 1;
        var offer = QuotationOffer.CreateDraft(req.Id, companyId, recipient.Id, version, validUntil, "EGP", now);
        var newItems = await QuotationOfferRules.CreateItemsAsync(store, requestItems, offer.Id, request.Items, now, cancellationToken);
        var offerSubtotal = QuotationOfferRules.SubtotalOf(newItems);
        offer.SetLineTotal(offerSubtotal, request.DiscountTotal, request.ShippingTotal, 0m, now);

        if (request.Submit)
        {
            offer.Submit(now);
            recipient.MarkOfferSubmitted(now);
            req.MarkOffersReceived(now);
            if (latest is { IsAcceptable: true })
            {
                if (!await store.TrySupersedeForRevisionAsync(latest.Id, latest.Version, now, cancellationToken))
                {
                    throw new BusinessRuleException(ErrorCodes.OfferAlreadyDecided);
                }
            }
        }

        await store.AddOfferAsync(offer, newItems, cancellationToken);
        await store.AddAuditAsync(
            AuditLog.Record("QuotationOfferCreated", nameof(QuotationOffer), offer.Id.ToString(), now, callers.Caller!.UserId),
            cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new QuotationOfferWriteResult(QuotationMapping.ToOfferDetail(offer, company, true, newItems), offer.VersionToken);
    }

    internal static async Task<Dictionary<Guid, QuotationItem>> LoadRequestItemsAsync(
        IQuotationStore store, Guid requestId, CancellationToken cancellationToken)
    {
        var rooms = await store.ListRoomsAsync(requestId, cancellationToken);
        if (rooms.Count == 0) return [];
        var items = await store.ListItemsAsync(rooms.Select(room => room.Id).ToArray(), cancellationToken);
        return items.ToDictionary(item => item.Id);
    }
}

// ---------------------------------------------------------------------------------------------
// Vendor: edit draft, submit draft, revise (new version) or withdraw (PATCH, If-Match)
// ---------------------------------------------------------------------------------------------

public sealed record QuotationOfferWriteResult(QuotationOfferDetailDto Detail, uint Version);

public sealed record PatchQuotationOfferCommand(
    Guid Id,
    IReadOnlyList<QuotationOfferItemInput>? Items,
    decimal? DiscountTotal,
    decimal? ShippingTotal,
    int? DeliveryDays,
    bool? InstallationIncluded,
    DateTimeOffset? ValidUntil,
    string? NotesAr,
    string? NotesEn,
    bool? Submit,
    bool? Withdraw,
    string? IfMatch) : IRequireAuthenticatedCaller, IRequest<QuotationOfferWriteResult>;

public sealed class PatchQuotationOfferHandler(
    IQuotationStore store,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<PatchQuotationOfferCommand, QuotationOfferWriteResult>
{
    public async Task<QuotationOfferWriteResult> Handle(PatchQuotationOfferCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.VendorQuotationWrite)) throw new ForbiddenException();
        if (string.IsNullOrWhiteSpace(request.IfMatch)) throw new BusinessRuleException(ErrorCodes.PreconditionRequired);

        var now = clock.GetUtcNow();
        await using var transaction = await store.BeginTransactionAsync(cancellationToken);

        var offer = await store.FindOfferAsync(request.Id, cancellationToken);
        if (offer is null) throw new NotFoundException(ErrorCodes.NotFound);

        var row = await store.LockRequestAsync(offer.QuotationRequestId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        var (companyId, recipient, req) = await VendorQuoteSupport.RequireAssignedAsync(
            store, callers, offer.QuotationRequestId, forWriting: true, cancellationToken);
        if (offer.CompanyId != companyId) throw new NotFoundException(ErrorCodes.NotFound);

        // Fresh token read after the lock: a concurrent writer may have committed while we waited.
        var current = (await store.ListOffersForCompanyAsync(req.Id, companyId, cancellationToken))
            .SingleOrDefault(row2 => row2.Id == offer.Id) ?? throw new NotFoundException(ErrorCodes.NotFound);
        if (!QuotationEtag.Matches(request.IfMatch, current.VersionToken))
        {
            throw new BusinessRuleException(ErrorCodes.ConcurrencyConflict);
        }

        if (request.Withdraw == true)
        {
            if (current.Status == QuotationOfferStatus.Withdrawn)
            {
                var already = await DetailAsync(store, current, req.Id, companyId, now, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new QuotationOfferWriteResult(already, current.VersionToken);
            }

            if (current.Status is not (QuotationOfferStatus.Submitted or QuotationOfferStatus.Viewed))
            {
                throw new BusinessRuleException(ErrorCodes.OfferAlreadyDecided);
            }

            if (!await store.TryWithdrawOfferAsync(current.Id, companyId, current.Version, now, cancellationToken))
            {
                throw new BusinessRuleException(ErrorCodes.OfferAlreadyDecided);
            }

            await store.AddAuditAsync(
                AuditLog.Record("QuotationOfferWithdrawn", nameof(QuotationOffer), current.Id.ToString(), now, caller.UserId),
                cancellationToken);
            await store.SaveChangesAsync(cancellationToken);
            var withdrawn = (await store.ListOffersForCompanyAsync(req.Id, companyId, cancellationToken))
                .Single(row2 => row2.Id == current.Id);
            var detail = await DetailAsync(store, withdrawn, req.Id, companyId, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new QuotationOfferWriteResult(detail, withdrawn.VersionToken);
        }

        if (now >= req.ExpiresAt || req.Status == QuotationRequestStatus.Expired)
        {
            throw new BusinessRuleException(ErrorCodes.QuotationExpired);
        }

        var maxVersion = await store.MaxOfferVersionAsync(req.Id, companyId, cancellationToken);
        if (current.Version != maxVersion) throw new BusinessRuleException(ErrorCodes.OfferNotLatest);
        if (current.Status is QuotationOfferStatus.Accepted or QuotationOfferStatus.Declined
            or QuotationOfferStatus.Expired or QuotationOfferStatus.Superseded or QuotationOfferStatus.Withdrawn)
        {
            throw new BusinessRuleException(ErrorCodes.OfferAlreadyDecided);
        }

        var requestItems = await CreateQuotationOfferHandler.LoadRequestItemsAsync(store, req.Id, cancellationToken);
        var existingItems = await store.ListOfferItemsAsync(current.Id, cancellationToken);
        var company = QuotationMapping.ToCompany(await store.FindCompanyAsync(companyId, cancellationToken), companyId);

        if (current.IsDraft)
        {
            var draft = await store.FindOfferAsync(current.Id, cancellationToken)
                ?? throw new NotFoundException(ErrorCodes.NotFound);
            var validUntil = request.ValidUntil ?? draft.ValidUntil;
            QuotationOfferRules.ValidateValidUntil(req, validUntil, now);
            var discount = request.DiscountTotal ?? draft.DiscountTotal;
            var shipping = request.ShippingTotal ?? draft.ShippingTotal;
            QuotationOfferRules.ValidateMoney(discount, shipping);
            if (request.DeliveryDays is < 0) throw new BusinessRuleException(ErrorCodes.ValidationError);

            IReadOnlyList<QuotationOfferItem> items = existingItems;
            if (request.Items is not null)
            {
                var rebuilt = await QuotationOfferRules.CreateItemsAsync(store, requestItems, draft.Id, request.Items, now, cancellationToken);
                items = rebuilt;
                 await store.ReplaceOfferItemsAsync(draft.Id, rebuilt, cancellationToken);
            }

            draft.UpdateDraft(
                validUntil,
                discount,
                shipping,
                request.NotesAr ?? draft.TermsAr,
                request.NotesEn ?? draft.TermsEn,
                request.DeliveryDays ?? draft.DeliveryDays,
                request.InstallationIncluded ?? draft.InstallationIncluded,
                now);
            draft.SetLineTotal(QuotationOfferRules.SubtotalOf(items), discount, shipping, 0m, now);

            if (request.Submit == true)
            {
                draft.Submit(now);
                recipient.MarkOfferSubmitted(now);
                req.MarkOffersReceived(now);
            }

            await store.AddAuditAsync(
                AuditLog.Record("QuotationOfferUpdated", nameof(QuotationOffer), draft.Id.ToString(), now, caller.UserId),
                cancellationToken);
            await store.SaveChangesAsync(cancellationToken);
            var saved = (await store.ListOffersForCompanyAsync(req.Id, companyId, cancellationToken))
                .Single(row2 => row2.Id == draft.Id);
            var detail = QuotationMapping.ToOfferDetail(saved, company, true, items);
            await transaction.CommitAsync(cancellationToken);
            return new QuotationOfferWriteResult(detail, saved.VersionToken);
        }

        // Revision: supersede the sent version conditionally (one winner), then insert n+1.
        if (!await store.TrySupersedeForRevisionAsync(current.Id, current.Version, now, cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.OfferAlreadyDecided);
        }

        var revisionValidUntil = request.ValidUntil ?? current.ValidUntil;
        QuotationOfferRules.ValidateValidUntil(req, revisionValidUntil, now);
        var revisionDiscount = request.DiscountTotal ?? current.DiscountTotal;
        var revisionShipping = request.ShippingTotal ?? current.ShippingTotal;
        QuotationOfferRules.ValidateMoney(revisionDiscount, revisionShipping);
        if (request.DeliveryDays is < 0) throw new BusinessRuleException(ErrorCodes.ValidationError);

        var next = QuotationOffer.CreateDraft(
            req.Id, companyId, recipient.Id, current.Version + 1, revisionValidUntil, current.Currency, now);
        var inputs = request.Items ?? QuotationOfferRules.ToInputs(existingItems);
        var nextItems = await QuotationOfferRules.CreateItemsAsync(store, requestItems, next.Id, inputs, now, cancellationToken);
        next.SetLineTotal(QuotationOfferRules.SubtotalOf(nextItems), revisionDiscount, revisionShipping, 0m, now);
        next.Submit(now);
        recipient.MarkOfferSubmitted(now);
        req.MarkOffersReceived(now);

        await store.AddOfferAsync(next, nextItems, cancellationToken);
        await store.AddAuditAsync(
            AuditLog.Record("QuotationOfferRevised", nameof(QuotationOffer), next.Id.ToString(), now, caller.UserId),
            cancellationToken);
        await store.SaveChangesAsync(cancellationToken);

        var savedRevision = (await store.ListOffersForCompanyAsync(req.Id, companyId, cancellationToken))
            .Single(row2 => row2.Id == next.Id);
        var revisionDetail = QuotationMapping.ToOfferDetail(savedRevision, company, true, nextItems);
        await transaction.CommitAsync(cancellationToken);
        return new QuotationOfferWriteResult(revisionDetail, savedRevision.VersionToken);
    }

    private static async Task<QuotationOfferDetailDto> DetailAsync(
        IQuotationStore store,
        QuotationOffer offer,
        Guid requestId,
        Guid companyId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var company = QuotationMapping.ToCompany(await store.FindCompanyAsync(companyId, cancellationToken), companyId);
        var items = await store.ListOfferItemsAsync(offer.Id, cancellationToken);
        var maxVersion = await store.MaxOfferVersionAsync(requestId, companyId, cancellationToken);
        return QuotationMapping.ToOfferDetail(offer, company, offer.Version == maxVersion, items);
    }
}

// ---------------------------------------------------------------------------------------------
// Customer: list received offers (vendor caller sees only its own rows — INV-55)
// ---------------------------------------------------------------------------------------------

public sealed record ListQuotationOffersQuery(
    Guid RequestId,
    IReadOnlyList<string>? Statuses,
    string? Sort,
    int PageIndex,
    int PageSize) : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<QuotationOfferDetailDto>>;

public sealed class ListQuotationOffersHandler(
    IQuotationStore store,
    ICallerContextAccessor callers) : IRequestHandler<ListQuotationOffersQuery, PaginatedResponse<QuotationOfferDetailDto>>
{
    private static readonly string[] ValidSorts = ["total", "validUntil", "submittedAt"];

    public async Task<PaginatedResponse<QuotationOfferDetailDto>> Handle(
        ListQuotationOffersQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (request.PageIndex < 1 || request.PageSize is < 1 or > 100) throw new BusinessRuleException(ErrorCodes.ValidationError);

        var isAdmin = caller.Has(Permissions.AdminQuotationsManage);
        var isCustomer = caller.Has(Permissions.QuotationRead);
        var isVendor = caller.Has(Permissions.VendorQuotationRead) || caller.Has(Permissions.VendorQuotationWrite);
        if (!isAdmin && !isCustomer && !isVendor) throw new ForbiddenException();

        var row = await store.FindRequestAsync(request.RequestId, cancellationToken);
        var owner = row is not null && row.CustomerUserId == caller.UserId;
        Guid? vendorCompanyId = null;

        if (!isAdmin && !owner)
        {
            if (isVendor && row is not null)
            {
                var companyId = caller.ActiveCompanyId ?? throw new ForbiddenException();
                var recipient = await store.FindRecipientAsync(request.RequestId, companyId, cancellationToken);
                if (recipient is null) throw new NotFoundException(ErrorCodes.NotFound);
                vendorCompanyId = companyId;
            }
            else if (isCustomer && row is not null)
            {
                throw new NotFoundException(ErrorCodes.NotFound);
            }
            else
            {
                throw new NotFoundException(ErrorCodes.NotFound);
            }
        }

        if (row is null) throw new NotFoundException(ErrorCodes.NotFound);

        var sort = string.IsNullOrWhiteSpace(request.Sort) ? "total" : request.Sort.Trim();
        var descending = sort.StartsWith('-');
        var sortField = descending ? sort[1..] : sort;
        if (!ValidSorts.Contains(sortField, StringComparer.Ordinal)) throw new BusinessRuleException(ErrorCodes.InvalidSort);

        var statusFilters = (request.Statuses ?? [])
            .SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        foreach (var status in statusFilters)
        {
            if (!Enum.TryParse<QuotationOfferStatus>(status, true, out _)) throw new BusinessRuleException(ErrorCodes.InvalidFilter);
        }

        var all = vendorCompanyId is { } scoped
            ? await store.ListOffersForCompanyAsync(row.Id, scoped, cancellationToken)
            : await store.ListOffersForRequestAsync(row.Id, cancellationToken);
        var sent = all.Where(offer => offer.Status != QuotationOfferStatus.Draft).ToArray();
        var latestByCompany = sent.GroupBy(offer => offer.CompanyId)
            .ToDictionary(group => group.Key, group => group.Max(offer => offer.Version));

        IEnumerable<QuotationOffer> filtered = sent;
        if (statusFilters.Length > 0)
        {
            var statusSet = statusFilters.Select(status => Enum.Parse<QuotationOfferStatus>(status, true)).ToHashSet();
            filtered = filtered.Where(offer => statusSet.Contains(offer.Status));
        }

        IOrderedEnumerable<QuotationOffer> orderedBy = sortField switch
        {
            "validUntil" => descending ? filtered.OrderByDescending(o => o.ValidUntil) : filtered.OrderBy(o => o.ValidUntil),
            "submittedAt" => descending ? filtered.OrderByDescending(o => o.SubmittedAt) : filtered.OrderBy(o => o.SubmittedAt),
            _ => descending ? filtered.OrderByDescending(o => o.TotalAmount) : filtered.OrderBy(o => o.TotalAmount),
        };
        var ordered = Enumerable.ThenBy(Enumerable.ThenBy(orderedBy, offer => offer.CreatedAt), offer => offer.Id).ToArray();
        var totalCount = ordered.Length;
        var page = ordered.Skip((request.PageIndex - 1) * request.PageSize).Take(request.PageSize).ToArray();
        var items = page.Length == 0
            ? []
            : await store.ListOfferItemsForOffersAsync(page.Select(offer => offer.Id).ToArray(), cancellationToken);

        var companies = new Dictionary<Guid, QuotationCompanyDto>();
        foreach (var companyId in page.Select(offer => offer.CompanyId).Distinct())
        {
            companies[companyId] = QuotationMapping.ToCompany(await store.FindCompanyAsync(companyId, cancellationToken), companyId);
        }

        var data = page.Select(offer => QuotationMapping.ToOfferDetail(
            offer,
            companies[offer.CompanyId],
            latestByCompany[offer.CompanyId] == offer.Version,
            items.Where(item => item.QuotationOfferId == offer.Id).ToArray())).ToArray();

        return new PaginatedResponse<QuotationOfferDetailDto>(request.PageIndex, request.PageSize, totalCount, data);
    }
}

// ---------------------------------------------------------------------------------------------
// Customer: compare offers (explicit customer action marks included offers Viewed)
// ---------------------------------------------------------------------------------------------

public sealed record CompareOffersCommand(
    Guid RequestId,
    IReadOnlyList<Guid>? OfferIds,
    bool IncludeUnavailable) : IRequireAuthenticatedCaller, IRequest<OfferComparisonDto>;

public sealed class CompareOffersHandler(
    IQuotationStore store,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<CompareOffersCommand, OfferComparisonDto>
{
    /// <summary>Documented constant: best value covers at least 90% of the requested items.</summary>
    public const decimal BestValueCoverage = 0.90m;

    public async Task<OfferComparisonDto> Handle(CompareOffersCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.QuotationWrite)) throw new ForbiddenException();

        var now = clock.GetUtcNow();
        await using var transaction = await store.BeginTransactionAsync(cancellationToken);

        var row = await store.LockRequestAsync(request.RequestId, cancellationToken);
        if (row is null || row.CustomerUserId != caller.UserId) throw new NotFoundException(ErrorCodes.NotFound);

        if (now >= row.ExpiresAt || row.Status == QuotationRequestStatus.Expired)
        {
            throw new BusinessRuleException(ErrorCodes.QuotationExpired);
        }

        if (row.Status is not (QuotationRequestStatus.Open or QuotationRequestStatus.OffersReceived))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var all = (await store.ListOffersForRequestAsync(row.Id, cancellationToken))
            .Where(offer => offer.Status != QuotationOfferStatus.Draft)
            .ToArray();
        var latestByCompany = all.GroupBy(offer => offer.CompanyId)
            .ToDictionary(group => group.Key, group => group.Max(offer => offer.Version));
        var latestOffers = all.Where(offer => latestByCompany[offer.CompanyId] == offer.Version).ToArray();

        QuotationOffer[] selected;
        if (request.OfferIds is not null)
        {
            if (request.OfferIds.Count == 0) throw new BusinessRuleException(ErrorCodes.ValidationError);
            var wanted = request.OfferIds.Distinct().ToArray();
            selected = [];
            var list = new List<QuotationOffer>();
            foreach (var offerId in wanted)
            {
                var match = all.FirstOrDefault(offer => offer.Id == offerId)
                    ?? throw new NotFoundException(ErrorCodes.NotFound);
                if (latestByCompany[match.CompanyId] != match.Version) throw new BusinessRuleException(ErrorCodes.OfferNotLatest);
                if (!request.IncludeUnavailable && !match.IsAcceptable) throw new BusinessRuleException(ErrorCodes.OfferNotLatest);
                list.Add(match);
            }

            selected = list.ToArray();
        }
        else
        {
            selected = request.IncludeUnavailable
                ? latestOffers
                : latestOffers.Where(offer => offer.IsAcceptable).ToArray();
        }

        var toMark = selected.Where(offer => offer.Status == QuotationOfferStatus.Submitted)
            .Select(offer => offer.Id).ToArray();
        if (toMark.Length > 0)
        {
            await store.MarkOffersViewedAsync(row.Id, toMark, now, cancellationToken);
            await store.SaveChangesAsync(cancellationToken);
        }

        var fresh = (await store.ListOffersForRequestAsync(row.Id, cancellationToken)).ToDictionary(offer => offer.Id);
        selected = selected.Select(offer => fresh[offer.Id]).ToArray();

        var requestItems = await CreateQuotationOfferHandler.LoadRequestItemsAsync(store, row.Id, cancellationToken);
        var offerItems = selected.Length == 0
            ? []
            : await store.ListOfferItemsForOffersAsync(selected.Select(offer => offer.Id).ToArray(), cancellationToken);
        var companies = new Dictionary<Guid, QuotationCompanyDto>();
        foreach (var companyId in selected.Select(offer => offer.CompanyId).Distinct())
        {
            companies[companyId] = QuotationMapping.ToCompany(await store.FindCompanyAsync(companyId, cancellationToken), companyId);
        }

        var offerDetails = selected
            .OrderBy(offer => offer.TotalAmount).ThenBy(offer => offer.SubmittedAt).ThenBy(offer => offer.Id)
            .Select(offer => QuotationMapping.ToOfferDetail(
                offer,
                companies[offer.CompanyId],
                true,
                offerItems.Where(item => item.QuotationOfferId == offer.Id).ToArray()))
            .ToArray();

        var matrix = new List<ComparisonMatrixRowDto>();
        foreach (var item in requestItems.Values.OrderBy(item => item.CreatedAt).ThenBy(item => item.Id))
        {
            var cells = new List<ComparisonCellDto>();
            foreach (var offer in selected.OrderBy(offer => offer.TotalAmount).ThenBy(offer => offer.Id))
            {
                var lines = offerItems.Where(line => line.QuotationOfferId == offer.Id && line.QuotationItemId == item.Id).ToArray();
                if (lines.Length == 0)
                {
                    cells.Add(new ComparisonCellDto(offer.Id, false, null, null, null));
                    continue;
                }

                var quantity = lines.Sum(line => line.Quantity);
                var lineTotal = lines.Sum(line => line.LineTotal);
                var unit = quantity > 0 ? Math.Round(lineTotal / quantity, 2, MidpointRounding.AwayFromZero) : (decimal?)null;
                cells.Add(new ComparisonCellDto(offer.Id, true, unit, lineTotal, null));
            }

            matrix.Add(new ComparisonMatrixRowDto(item.Id, item.DescriptionAr, item.DescriptionEn, item.Quantity, cells));
        }

        Guid? cheapest = null;
        Guid? fastest = null;
        Guid? bestValue = null;
        if (selected.Length > 0)
        {
            var orderedByTotal = selected.OrderBy(offer => offer.TotalAmount)
                .ThenBy(offer => offer.SubmittedAt ?? DateTimeOffset.MaxValue).ThenBy(offer => offer.Id).ToArray();
            cheapest = orderedByTotal[0].Id;

            var withDays = orderedByTotal.Where(offer => offer.DeliveryDays is not null)
                .OrderBy(offer => offer.DeliveryDays).ThenBy(offer => offer.TotalAmount).ThenBy(offer => offer.Id).ToArray();
            if (withDays.Length > 0) fastest = withDays[0].Id;

            if (requestItems.Count > 0)
            {
                foreach (var offer in orderedByTotal)
                {
                    var offerLines = offerItems.Where(line => line.QuotationOfferId == offer.Id).ToArray();
                    var covered = requestItems.Values.Count(item => offerLines.Any(line =>
                        line.QuotationItemId == item.Id && line.Quantity >= item.Quantity));
                    if (covered >= requestItems.Count * BestValueCoverage)
                    {
                        bestValue = offer.Id;
                        break;
                    }
                }
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new OfferComparisonDto(offerDetails, matrix, cheapest, fastest, bestValue);
    }
}
