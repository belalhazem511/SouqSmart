using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Shopping;

namespace SouqSmart.API.Controllers;

/// <summary>
/// The buyer wishlist (S6). Every route is owner-scoped: a foreign row is not found, never forbidden
/// (INV-07), and the cursor is opaque.
/// </summary>
[ApiController]
[Authorize]
[EnableRateLimiting(RateLimitPolicies.CartWrite)]
[Route("api/v1/wishlist")]
public sealed class WishlistController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(CursorPage<WishlistItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<CursorPage<WishlistItemDto>>> List(
        [FromQuery] string? cursor,
        [FromQuery] int limit = 24,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(new ListWishlistQuery(cursor, limit), cancellationToken));

    [HttpPost("items")]
    [ProducesResponseType(typeof(WishlistItemDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<WishlistItemDto>> Add(
        AddWishlistItemRequest request,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new AddWishlistItemCommand(request.ProductId, request.VariantId),
            cancellationToken);

        return StatusCode(
            result.Created ? StatusCodes.Status201Created : StatusCodes.Status200OK,
            result.Item);
    }

    [HttpDelete("items/{itemId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(Guid itemId, CancellationToken cancellationToken)
    {
        await mediator.Send(new RemoveWishlistItemCommand(itemId), cancellationToken);
        return NoContent();
    }
}
