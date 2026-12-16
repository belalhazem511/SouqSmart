using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Features.Finance;

namespace SouqSmart.API.Controllers;

/// <summary>
/// Provider callbacks are anonymous by design: the signature is the only identity, and it is verified
/// before the body is parsed. No session, no CSRF cookie and no provider name ever reaches a response.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/v1/webhooks")]
public sealed class WebhooksController(IMediator mediator) : ControllerBase
{
    public const string SignatureHeader = "X-Payment-Signature";
    public const string TimestampHeader = "X-Payment-Timestamp";

    [HttpPost("payments/{provider}")]
    [EnableRateLimiting(RateLimitPolicies.Webhook)]
    public async Task<ActionResult<WebhookResult>> Payment(
        string provider,
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken);

        var result = await mediator.Send(
            new PaymentWebhookCommand(
                provider,
                Request.Headers[SignatureHeader].FirstOrDefault(),
                Request.Headers[TimestampHeader].FirstOrDefault(),
                body),
            cancellationToken);

        return Ok(result);
    }
}
