using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Offers;

namespace SouqSmart.API.Controllers;

/// <summary>
/// The vendor offer routes. The selling company is the session membership only (A-6/INV-03): no
/// route or body carries a company id, so a foreign offer is simply not found.
/// </summary>
[ApiController]
[Authorize]
[EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
[Route("api/v1/vendor/offers")]
public sealed class VendorOffersController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PaginatedResponse<VendorOfferDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<VendorOfferDto>>> List(
        [FromQuery] string[]? status,
        [FromQuery] Guid? productId,
        [FromQuery] Guid? variantId,
        [FromQuery] bool lowStockOnly = false,
        [FromQuery] string? q = null,
        [FromQuery] string sort = "updatedAt",
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListVendorOffersQuery(status ?? [], productId, variantId, lowStockOnly, q, sort, pageIndex, pageSize),
            cancellationToken));

    /// <summary>The offer and its opening stock are written in one transaction.</summary>
    [HttpPost("~/api/v1/vendor/products/{productId:guid}/offers")]
    [ProducesResponseType(typeof(VendorOfferDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<VendorOfferDto>> Create(
        Guid productId,
        CreateVendorOfferRequest request,
        CancellationToken cancellationToken)
    {
        var offer = await mediator.Send(
            new CreateVendorOfferCommand(
                productId,
                request.VariantId,
                request.Price,
                request.CompareAtPrice,
                request.MinOrderQuantity,
                request.MaxOrderQuantity,
                request.InitialQuantity,
                request.LowStockThreshold,
                request.DeliveryEstimateDays?.Min,
                request.DeliveryEstimateDays?.Max,
                request.Publish),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, offer);
    }

    [HttpPatch("{offerId:guid}")]
    [ProducesResponseType(typeof(VendorOfferDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<VendorOfferDto>> Update(
        Guid offerId,
        UpdateVendorOfferRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new UpdateVendorOfferCommand(
                offerId,
                request.Price,
                request.CompareAtPrice,
                request.MinOrderQuantity,
                request.MaxOrderQuantity,
                request.Status,
                request.LowStockThreshold,
                request.DeliveryEstimateDays?.Min,
                request.DeliveryEstimateDays?.Max),
            cancellationToken));

    [HttpPost("{offerId:guid}/archive")]
    [ProducesResponseType(typeof(ArchiveOfferResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<ArchiveOfferResult>> Archive(
        Guid offerId,
        [FromQuery] bool force = false,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(new ArchiveVendorOfferCommand(offerId, force), cancellationToken));
}

public sealed record DeliveryEstimateRequest(int Min, int Max);

public sealed record CreateVendorOfferRequest(
    Guid VariantId,
    decimal Price,
    decimal? CompareAtPrice,
    int? MinOrderQuantity,
    int? MaxOrderQuantity,
    int? InitialQuantity,
    int? LowStockThreshold,
    DeliveryEstimateRequest? DeliveryEstimateDays,
    bool? Publish);

public sealed record UpdateVendorOfferRequest(
    decimal? Price,
    decimal? CompareAtPrice,
    int? MinOrderQuantity,
    int? MaxOrderQuantity,
    string? Status,
    int? LowStockThreshold,
    DeliveryEstimateRequest? DeliveryEstimateDays);
