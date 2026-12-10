using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Offers;

namespace SouqSmart.API.Controllers;

/// <summary>The vendor stock routes. Every row is scoped by the session company.</summary>
[ApiController]
[Authorize]
[EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
[Route("api/v1/vendor/inventory")]
public sealed class VendorInventoryController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PaginatedResponse<InventoryRowDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<InventoryRowDto>>> List(
        [FromQuery] Guid? productId,
        [FromQuery] Guid? variantId,
        [FromQuery] bool lowStockOnly = false,
        [FromQuery] bool outOfStockOnly = false,
        [FromQuery] string sort = "sku",
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListVendorInventoryQuery(productId, variantId, lowStockOnly, outOfStockOnly, sort, pageIndex, pageSize),
            cancellationToken));

    /// <summary>A change below the reserved quantity is refused, never applied as a negative.</summary>
    [HttpPatch("{inventoryId:guid}")]
    [ProducesResponseType(typeof(InventoryRowDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InventoryRowDto>> Update(
        Guid inventoryId,
        UpdateVendorInventoryRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new UpdateVendorInventoryCommand(
                inventoryId,
                request.SetQuantity,
                request.AdjustBy,
                request.Reason,
                request.Note,
                request.LowStockThreshold,
                request.ExpectedVersion),
            cancellationToken));
}

public sealed record UpdateVendorInventoryRequest(
    int? SetQuantity,
    int? AdjustBy,
    string Reason,
    string? Note,
    int? LowStockThreshold,
    int? ExpectedVersion);
