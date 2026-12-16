using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Quotations;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.API.Controllers;

/// <summary>The customer quotation routes. Permissions and ownership are checked in the handlers.</summary>
[ApiController]
[Authorize]
[Route("api/v1/quotations")]
public sealed class QuotationsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    [ProducesResponseType(typeof(PaginatedResponse<QuotationSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<QuotationSummaryDto>>> List(
        [FromQuery] string[]? status,
        [FromQuery] DateTimeOffset? createdFrom,
        [FromQuery] DateTimeOffset? createdTo,
        [FromQuery] string? sort,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListQuotationsQuery(status ?? [], createdFrom, createdTo, sort, pageIndex, pageSize),
            cancellationToken));

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.QuotationCreate)]
    [ProducesResponseType(typeof(QuotationDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<QuotationDetailDto>> Create(
        CreateQuotationRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var address = request.Address is null
            ? new QuotationAddressInput(string.Empty, string.Empty, string.Empty, null, null, null, null)
            : new QuotationAddressInput(
                request.Address.GovernorateId,
                request.Address.CityId,
                request.Address.Line1,
                request.Address.Building,
                request.Address.Floor,
                request.Address.Apartment,
                request.Address.Notes);

        var rooms = (request.Rooms ?? []).Select(room => new QuotationRoomInput(
            room.RoomTypeId,
            room.NameAr,
            room.NameEn,
            (room.Items ?? []).Select(item => new QuotationItemInput(
                item.DescriptionAr,
                item.DescriptionEn,
                item.CategoryId,
                item.Quantity,
                item.Notes,
                item.ProductVariantId)).ToArray())).ToArray();

        var detail = await mediator.Send(
            new CreateQuotationCommand(
                request.PropertyTypeId,
                address,
                rooms,
                request.BudgetRange is null ? null : new QuotationBudgetInput(request.BudgetRange.Min, request.BudgetRange.Max),
                request.PreferredContact is null ? null : new QuotationContactInput(request.PreferredContact.Phone, request.PreferredContact.Email),
                request.ExpiresInDays,
                request.Description,
                request.PreferredStartDate,
                idempotencyKey),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, detail);
    }

    [HttpGet("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    [ProducesResponseType(typeof(QuotationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<QuotationDetailDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetQuotationQuery(id), cancellationToken);
        Response.Headers.ETag = QuotationEtag.Format(result.Version);
        return Ok(result.Detail);
    }

    [HttpPatch("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    [ProducesResponseType(typeof(QuotationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<QuotationDetailDto>> Patch(
        Guid id,
        PatchQuotationRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        var address = request.Address is null
            ? null
            : new QuotationAddressInput(
                request.Address.GovernorateId,
                request.Address.CityId,
                request.Address.Line1,
                request.Address.Building,
                request.Address.Floor,
                request.Address.Apartment,
                request.Address.Notes);
        var rooms = request.Rooms?.Select(room => new QuotationRoomInput(
            room.RoomTypeId,
            room.NameAr,
            room.NameEn,
            (room.Items ?? []).Select(item => new QuotationItemInput(
                item.DescriptionAr,
                item.DescriptionEn,
                item.CategoryId,
                item.Quantity,
                item.Notes,
                item.ProductVariantId)).ToArray())).ToArray();

        var result = await mediator.Send(
            new PatchQuotationCommand(
                id,
                request.PropertyTypeId,
                address,
                rooms,
                request.BudgetRange is null ? null : new QuotationBudgetInput(request.BudgetRange.Min, request.BudgetRange.Max),
                request.PreferredContact is null ? null : new QuotationContactInput(request.PreferredContact.Phone, request.PreferredContact.Email),
                request.Description,
                request.PreferredStartDate,
                ifMatch),
            cancellationToken);
        Response.Headers.ETag = QuotationEtag.Format(result.Version);
        return Ok(result.Detail);
    }

    [HttpPost("{id:guid}/submit")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    [ProducesResponseType(typeof(QuotationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<QuotationDetailDto>> Submit(
        Guid id,
        SubmitQuotationRequest? request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new SubmitQuotationCommand(id, request?.CompanyIds, request?.CategoryIds, request?.ExpiresInDays, request?.AllowPartialOffers),
            cancellationToken));

    [HttpPost("{id:guid}/cancel")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    [ProducesResponseType(typeof(QuotationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<QuotationDetailDto>> Cancel(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CancelQuotationRequest? request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CancelQuotationCommand(id, request?.Reason), cancellationToken));

    [HttpGet("{id:guid}/offers")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    [ProducesResponseType(typeof(PaginatedResponse<QuotationOfferDetailDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<QuotationOfferDetailDto>>> Offers(
        Guid id,
        [FromQuery] string[]? status,
        [FromQuery] string? sort,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListQuotationOffersQuery(id, status ?? [], sort, pageIndex, pageSize),
            cancellationToken));

    [HttpPost("{id:guid}/compare")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    [ProducesResponseType(typeof(OfferComparisonDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<OfferComparisonDto>> Compare(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CompareOffersRequest? request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new CompareOffersCommand(id, request?.OfferIds, request?.IncludeUnavailable ?? false),
            cancellationToken));

    [HttpPost("{id:guid}/accept-offer")]
    [EnableRateLimiting(RateLimitPolicies.QuotationAccept)]
    [ProducesResponseType(typeof(AcceptOfferResultDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<AcceptOfferResultDto>> AcceptOffer(
        Guid id,
        AcceptOfferRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (request.ExpectedTotal is { Currency: { Length: > 0 } currency } && !string.Equals(currency, "EGP", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var result = await mediator.Send(
            new AcceptOfferCommand(
                id,
                request.OfferId,
                request.OfferVersion,
                request.ExpectedTotal?.Amount,
                request.ShippingAddressId,
                request.AcceptTerms,
                idempotencyKey),
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }
}

public sealed record QuotationAddressRequest(
    string GovernorateId,
    string CityId,
    string Line1,
    string? Building,
    string? Floor,
    string? Apartment,
    string? Notes);

public sealed record QuotationItemRequest(
    string DescriptionAr,
    string DescriptionEn,
    Guid? CategoryId,
    int Quantity,
    string? Notes,
    Guid? ProductVariantId = null);

public sealed record QuotationRoomRequest(
    Guid RoomTypeId,
    string? NameAr,
    string? NameEn,
    IReadOnlyList<QuotationItemRequest>? Items);

public sealed record QuotationBudgetRequest(decimal? Min, decimal? Max);

public sealed record QuotationContactRequest(string? Phone, string? Email);

public sealed record CreateQuotationRequest(
    Guid PropertyTypeId,
    QuotationAddressRequest? Address,
    IReadOnlyList<QuotationRoomRequest>? Rooms,
    QuotationBudgetRequest? BudgetRange = null,
    QuotationContactRequest? PreferredContact = null,
    int? ExpiresInDays = null,
    string? Description = null,
    DateOnly? PreferredStartDate = null);

public sealed record PatchQuotationRequest(
    Guid? PropertyTypeId = null,
    QuotationAddressRequest? Address = null,
    IReadOnlyList<QuotationRoomRequest>? Rooms = null,
    QuotationBudgetRequest? BudgetRange = null,
    QuotationContactRequest? PreferredContact = null,
    string? Description = null,
    DateOnly? PreferredStartDate = null);

public sealed record SubmitQuotationRequest(
    IReadOnlyList<Guid>? CompanyIds = null,
    IReadOnlyList<Guid>? CategoryIds = null,
    int? ExpiresInDays = null,
    bool? AllowPartialOffers = null);

public sealed record CancelQuotationRequest(string? Reason = null);

public sealed record CompareOffersRequest(
    IReadOnlyList<Guid>? OfferIds = null,
    bool? IncludeUnavailable = null);

public sealed record MoneyInput(decimal Amount, string? Currency = null);

public sealed record AcceptOfferRequest(
    Guid OfferId,
    int OfferVersion,
    MoneyInput? ExpectedTotal = null,
    Guid? ShippingAddressId = null,
    bool AcceptTerms = false);
