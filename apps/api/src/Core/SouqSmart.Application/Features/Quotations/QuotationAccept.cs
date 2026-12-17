using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Features.Orders;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Quotations;

/// <summary>
/// INV-52 / INV-53 / RACE-06: accept exactly one offer and convert the request into ONE order
/// through the shared S7 placement path, all in one transaction and idempotent by key.
/// </summary>
public sealed record AcceptOfferCommand(
    Guid RequestId,
    Guid OfferId,
    int OfferVersion,
    decimal? ExpectedTotalAmount,
    Guid? ShippingAddressId,
    bool AcceptTerms,
    string? IdempotencyKey) : IRequireAuthenticatedCaller, IRequest<AcceptOfferResultDto>;

public sealed class AcceptOfferHandler(
    IQuotationStore store,
    IOrderStore orders,
    IIdentityStore identity,
    IAccountStore account,
    IMediator mediator,
    ICallerContextAccessor callers) : IRequestHandler<AcceptOfferCommand, AcceptOfferResultDto>
{
    private const string Scope = "quotation.accept";

    public async Task<AcceptOfferResultDto> Handle(AcceptOfferCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.QuotationWrite)) throw new ForbiddenException();
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey)) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (request.OfferId == Guid.Empty || request.OfferVersion < 1) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (!request.AcceptTerms) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (request.ExpectedTotalAmount is < 0m) throw new BusinessRuleException(ErrorCodes.ValidationError);

        var keyHash = QuotationInputRules.HashKey(request.IdempotencyKey.Trim());
        var requestHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            request.RequestId,
            request.OfferId,
            request.OfferVersion,
            request.ExpectedTotalAmount,
            request.ShippingAddressId,
            request.AcceptTerms,
        })))).ToLowerInvariant();

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);

        // One time source for the whole decision: the database clock of this transaction. Skewed
        // application clocks on two API instances cannot accept after expiry or expire early.
        var now = await store.GetTransactionNowAsync(cancellationToken);

        // Same-key accepts serialize on the advisory lock: the first one converts and records its
        // response; every later one replays that stored response (or sees IN_PROGRESS while it runs).
        await store.AcquireIdempotencyLockAsync(Scope, keyHash, cancellationToken);
        var existing = await store.FindIdempotencyAsync(Scope, keyHash, cancellationToken);
        if (existing is not null)
        {
            if (existing.RequestHash != requestHash) throw new BusinessRuleException(ErrorCodes.IdempotencyKeyReused);
            if (existing.Status == IdempotencyStatus.Completed && existing.ResponseBody is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                return JsonSerializer.Deserialize<AcceptOfferResultDto>(existing.ResponseBody)!;
            }

            throw new BusinessRuleException(ErrorCodes.IdempotencyInProgress);
        }

        var record = IdempotencyRecord.Create(Scope, keyHash, requestHash, TimeSpan.FromHours(24), now);
        await store.AddIdempotencyAsync(record, cancellationToken);

        // RACE-06 / RACE-07: the request row lock orders this accept against any other accept,
        // against a vendor revision, against cancel and against the expiry sweep.
        var row = await store.LockRequestAsync(request.RequestId, cancellationToken);
        if (row is null || row.CustomerUserId != caller.UserId) throw new NotFoundException(ErrorCodes.NotFound);

        if (row.Status == QuotationRequestStatus.Converted) throw new BusinessRuleException(ErrorCodes.OfferAlreadyAccepted);
        if (now >= row.ExpiresAt || row.Status == QuotationRequestStatus.Expired)
        {
            throw new BusinessRuleException(ErrorCodes.QuotationExpired);
        }

        if (row.Status is not (QuotationRequestStatus.Open or QuotationRequestStatus.OffersReceived))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var offer = await store.FindOfferAsync(request.OfferId, cancellationToken);
        if (offer is null || offer.QuotationRequestId != row.Id) throw new NotFoundException(ErrorCodes.NotFound);

        switch (offer.Status)
        {
            case QuotationOfferStatus.Accepted:
                throw new BusinessRuleException(ErrorCodes.OfferAlreadyAccepted);
            case QuotationOfferStatus.Expired:
                throw new BusinessRuleException(now > offer.ValidUntil ? ErrorCodes.OfferValidityElapsed : ErrorCodes.OfferAlreadyDecided);
            case QuotationOfferStatus.Superseded:
            case QuotationOfferStatus.Draft:
                throw new BusinessRuleException(ErrorCodes.OfferNotLatest);
            case QuotationOfferStatus.Withdrawn:
            case QuotationOfferStatus.Declined:
                throw new BusinessRuleException(ErrorCodes.OfferAlreadyDecided);
        }

        var maxVersion = await store.MaxOfferVersionAsync(row.Id, offer.CompanyId, cancellationToken);
        if (offer.Version != maxVersion) throw new BusinessRuleException(ErrorCodes.OfferNotLatest);
        if (offer.Version != request.OfferVersion) throw new BusinessRuleException(ErrorCodes.OfferNotLatest);
        if (now > offer.ValidUntil) throw new BusinessRuleException(ErrorCodes.OfferValidityElapsed);
        if (request.ExpectedTotalAmount is { } expected && Math.Abs(expected - offer.TotalAmount) > 0.001m)
        {
            throw new BusinessRuleException(ErrorCodes.PriceChanged);
        }

        // Conditional accept on the exact version that was read. The partial unique index
        // ux_quotation_offers_one_accepted is the final guard if this ever ran without the lock.
        if (!await store.TryAcceptOfferAsync(offer.Id, offer.CompanyId, offer.Version, now, cancellationToken))
        {
            var fresh = (await store.ListOffersForCompanyAsync(row.Id, offer.CompanyId, cancellationToken))
                .FirstOrDefault(candidate => candidate.Id == offer.Id);
            if (fresh?.Status == QuotationOfferStatus.Accepted) throw new BusinessRuleException(ErrorCodes.OfferAlreadyAccepted);
            if (fresh is null || fresh.Status is QuotationOfferStatus.Superseded or QuotationOfferStatus.Draft)
                throw new BusinessRuleException(ErrorCodes.OfferNotLatest);
            throw new BusinessRuleException(ErrorCodes.OfferAlreadyDecided);
        }

        var customerProfile = await identity.FindCustomerProfileAsync(caller.UserId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);

        var addressSnapshot = row.AddressSnapshot;
        if (request.ShippingAddressId is { } addressId)
        {
            var address = await account.FindAddressAsync(customerProfile.Id, addressId, cancellationToken)
                ?? throw new NotFoundException(ErrorCodes.NotFound);
            addressSnapshot = JsonSerializer.Serialize(new
            {
                addressId = address.Id,
                recipientName = address.RecipientName,
                phone = address.Phone,
                governorate = address.Governorate,
                city = address.City,
                district = address.District,
                streetLine1 = address.StreetLine1,
                streetLine2 = address.StreetLine2,
                buildingNumber = address.BuildingNumber,
                floor = address.Floor,
                apartment = address.Apartment,
                postalCode = address.PostalCode,
            });
        }

        var offerItems = await store.ListOfferItemsAsync(offer.Id, cancellationToken);
        var lines = new List<OrderPlacementLine>();
        foreach (var item in offerItems)
        {
            if (item.ProductVariantId is { } variantId)
            {
                var catalog = await store.FindVariantForQuoteAsync(offer.CompanyId, variantId, cancellationToken);
                if (catalog?.ActiveOffer is null) throw new BusinessRuleException(ErrorCodes.OutOfStock);
                lines.Add(new OrderPlacementLine(
                    offer.CompanyId,
                    catalog.ActiveOffer.Id,
                    catalog.ActiveOffer.Id,
                    catalog.Product.Id,
                    catalog.Variant.Id,
                    catalog.Product.NameAr,
                    catalog.Product.NameEn,
                    catalog.Variant.NameAr,
                    catalog.Variant.NameEn,
                    catalog.Variant.Sku,
                    item.UnitPrice,
                    item.Quantity,
                    0m,
                    item.LineTotal,
                    offer.Currency,
                    "quotation-" + row.RequestNumber + "-" + item.Id));
            }
            else
            {
                lines.Add(new OrderPlacementLine(
                    offer.CompanyId,
                    null,
                    null,
                    null,
                    null,
                    item.DescriptionAr,
                    item.DescriptionEn,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    item.UnitPrice,
                    item.Quantity,
                    0m,
                    item.LineTotal,
                    offer.Currency,
                    null));
            }
        }

        // Stock first: an unavailable line aborts the whole transaction (offer stays unaccepted,
        // request stays open, no reservation leaks).
        var reservationIds = await OrderPlacement.ReserveAsync(mediator, lines, cancellationToken)
            .ConfigureAwait(false);

        var placed = await OrderPlacement.BuildAndSaveAsync(
            orders,
            mediator,
            new OrderPlacementInput(
                caller.UserId,
                customerProfile.Id,
                offer.Currency,
                lines,
                offer.Subtotal,
                offer.DiscountTotal,
                offer.TaxTotal,
                offer.ShippingTotal,
                offer.TotalAmount,
                null,
                null,
                null,
                addressSnapshot,
                null,
                null,
                record.Id,
                null,
                caller.UserId,
                RecordInitialHistory: true,
                now),
            reservationIds,
            cancellationToken);

        row.Convert(offer.Id, placed.Order.Id, now);
        await store.SupersedeOtherOffersAsync(row.Id, offer.Id, now, cancellationToken);
        await store.AddAuditAsync(
            AuditLog.Record("QuotationOfferAccepted", nameof(QuotationRequest), row.Id.ToString(), now, caller.UserId),
            cancellationToken);

        var result = new AcceptOfferResultDto(
            row.Id,
            offer.Id,
            placed.Order.Id,
            placed.Order.OrderNumber,
            placed.Order.Status.ToString(),
            placed.PaymentGroup.Id,
            placed.Order.GrandTotal);

        record.Complete(StatusCodes.Created, JsonSerializer.Serialize(result), nameof(Order), placed.Order.Id, now);
        await store.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private static class StatusCodes
    {
        public const int Created = 201;
    }
}
