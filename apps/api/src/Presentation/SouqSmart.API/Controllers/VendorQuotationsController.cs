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

/// <summary>
/// Vendor quotation routes. The company is always the session membership (INV-03); a request the
/// company is not assigned to does not exist (404). Responses never include competitor data.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/vendor")]
public sealed class VendorQuotationsController(IMediator mediator) : ControllerBase
{
    [HttpGet("quotation-requests")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    [ProducesResponseType(typeof(PaginatedResponse<VendorQuotationSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<VendorQuotationSummaryDto>>> List(
        [FromQuery] string[]? status,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? cityId,
        [FromQuery] bool? hasSubmittedOffer,
        [FromQuery] DateTimeOffset? expiresBefore,
        [FromQuery] string? sort,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListVendorQuotationRequestsQuery(status ?? [], categoryId, cityId, hasSubmittedOffer, expiresBefore, sort, pageIndex, pageSize),
            cancellationToken));

    [HttpGet("quotation-requests/{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    [ProducesResponseType(typeof(VendorQuotationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<VendorQuotationDetailDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetVendorQuotationRequestQuery(id), cancellationToken));

    [HttpPost("quotation-offers")]
    [EnableRateLimiting(RateLimitPolicies.QuotationOfferWrite)]
    [ProducesResponseType(typeof(QuotationOfferDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<QuotationOfferDetailDto>> CreateOffer(
        CreateQuotationOfferRequest request,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new CreateQuotationOfferCommand(
                request.QuotationRequestId,
                MapItems(request.Items),
                MoneyAmount(request.Discount),
                MoneyAmount(request.Shipping),
                request.DeliveryDays,
                request.InstallationIncluded,
                request.ValidUntil,
                request.NotesAr,
                request.NotesEn,
                request.Submit ?? true),
            cancellationToken);
        Response.Headers.ETag = QuotationEtag.Format(result.Version);
        return StatusCode(StatusCodes.Status201Created, result.Detail);
    }

    [HttpPatch("quotation-offers/{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.QuotationOfferWrite)]
    [ProducesResponseType(typeof(QuotationOfferDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<QuotationOfferDetailDto>> PatchOffer(
        Guid id,
        PatchQuotationOfferRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new PatchQuotationOfferCommand(
                id,
                request.Items is null ? null : MapItems(request.Items),
                request.Discount is null ? null : MoneyAmount(request.Discount),
                request.Shipping is null ? null : MoneyAmount(request.Shipping),
                request.DeliveryDays,
                request.InstallationIncluded,
                request.ValidUntil,
                request.NotesAr,
                request.NotesEn,
                request.Submit,
                request.Withdraw,
                ifMatch),
            cancellationToken);
        Response.Headers.ETag = QuotationEtag.Format(result.Version);
        return Ok(result.Detail);
    }

    private static decimal MoneyAmount(MoneyInput? money)
    {
        if (money is null) return 0m;
        if (money.Currency is { Length: > 0 } currency && !string.Equals(currency, "EGP", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return money.Amount;
    }

    private static IReadOnlyList<QuotationOfferItemInput> MapItems(IReadOnlyList<QuotationOfferItemRequest>? items) =>
        (items ?? []).Select(item => new QuotationOfferItemInput(
            item.QuotationItemId,
            item.UnitPrice,
            item.Quantity,
            item.Brand,
            item.DescriptionAr,
            item.DescriptionEn,
            item.Notes,
            item.ProductVariantId,
            item.WarrantyMonths)).ToArray();
}

public sealed record QuotationOfferItemRequest(
    Guid? QuotationItemId,
    decimal UnitPrice,
    int Quantity,
    string? Brand = null,
    string? DescriptionAr = null,
    string? DescriptionEn = null,
    string? Notes = null,
    Guid? ProductVariantId = null,
    int? WarrantyMonths = null);

public sealed record CreateQuotationOfferRequest(
    Guid? QuotationRequestId,
    IReadOnlyList<QuotationOfferItemRequest>? Items,
    MoneyInput? Discount,
    MoneyInput? Shipping,
    int? DeliveryDays,
    bool? InstallationIncluded,
    DateTimeOffset? ValidUntil,
    string? NotesAr,
    string? NotesEn,
    bool? Submit = true);

public sealed record PatchQuotationOfferRequest(
    IReadOnlyList<QuotationOfferItemRequest>? Items = null,
    MoneyInput? Discount = null,
    MoneyInput? Shipping = null,
    int? DeliveryDays = null,
    bool? InstallationIncluded = null,
    DateTimeOffset? ValidUntil = null,
    string? NotesAr = null,
    string? NotesEn = null,
    bool? Submit = null,
    bool? Withdraw = null);
