using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Features.Orders;

namespace SouqSmart.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/checkout")]
public sealed class CheckoutController(IMediator mediator) : ControllerBase
{
    [HttpPost("validate")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    public async Task<ActionResult<CheckoutValidationDto>> Validate(ValidateCheckoutRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ValidateCheckoutCommand(request.AddressId, request.PaymentMethod, request.CouponCode), cancellationToken));

    [HttpPost("shipping-options")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    public async Task<ActionResult<IReadOnlyList<ShippingOptionDto>>> ShippingOptions(ShippingOptionsRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ShippingOptionsCommand(request.AddressId, request.CartItemIds), cancellationToken));

    [HttpPost("confirm")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    public async Task<ActionResult<CheckoutConfirmationDto>> Confirm(
        ConfirmCheckoutRequest request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ConfirmCheckoutCommand(request.AddressId, request.ShippingRateId, request.PaymentMethod, request.CouponCode, request.Notes, request.ExpectedGrandTotal, idempotencyKey), cancellationToken));
}

public sealed record ValidateCheckoutRequest(Guid? AddressId, string? PaymentMethod, string? CouponCode);
public sealed record ShippingOptionsRequest(Guid? AddressId, IReadOnlyList<Guid>? CartItemIds);
public sealed record ConfirmCheckoutRequest(Guid? AddressId, string? ShippingRateId, string PaymentMethod, string? CouponCode, string? Notes, decimal ExpectedGrandTotal);