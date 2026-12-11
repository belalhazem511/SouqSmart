using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Features.Shopping;

namespace SouqSmart.API.Controllers;

/// <summary>
/// The buyer cart (S6). A signed-in caller uses the cart keyed by the session user; an anonymous
/// caller uses the cart keyed by the httpOnly `ss_cart` token. The token is transport state, so no
/// route accepts an owner id from the body or the query (INV-03/INV-20).
/// </summary>
[ApiController]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.CartWrite)]
[Route("api/v1/cart")]
public sealed class CartController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CartDto>> Get(CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetCartQuery(GuestHashForRead()), cancellationToken));

    [HttpPost("items")]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CartDto>> Add(
        AddCartItemRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new AddCartItemCommand(request.OfferId, request.Quantity, request.Replace, GuestHashForWrite()),
            cancellationToken));

    [HttpPatch("items/{itemId:guid}")]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CartDto>> Update(
        Guid itemId,
        UpdateCartItemRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new UpdateCartItemCommand(itemId, request.Quantity, GuestHashForWrite()),
            cancellationToken));

    [HttpDelete("items/{itemId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(Guid itemId, CancellationToken cancellationToken)
    {
        await mediator.Send(new RemoveCartItemCommand(itemId, GuestHashForWrite()), cancellationToken);
        return NoContent();
    }

    [HttpPost("merge")]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CartDto>> Merge(
        MergeCartRequest? request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new MergeCartCommand(request?.Strategy ?? "Sum", GuestHashForRead()),
            cancellationToken));

    [HttpPost("apply-coupon")]
    [EnableRateLimiting(RateLimitPolicies.CouponApply)]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CartDto>> ApplyCoupon(
        ApplyCouponRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ApplyCouponCommand(request.Code), cancellationToken));

    [HttpDelete("coupon")]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CartDto>> RemoveCoupon(CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new RemoveCouponCommand(), cancellationToken));

    /// <summary>Reads never create a guest token; only the first guest write does.</summary>
    private string? GuestHashForRead() =>
        Request.Cookies[AuthCookies.GuestCart] is { Length: > 0 } token ? CartTokens.Hash(token) : null;

    private string GuestHashForWrite()
    {
        var token = Request.Cookies[AuthCookies.GuestCart];

        if (string.IsNullOrWhiteSpace(token))
        {
            token = AuthCookies.NewGuestCartToken();
            AuthCookies.WriteGuestCart(HttpContext, token);
        }

        return CartTokens.Hash(token);
    }
}
