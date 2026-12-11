using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Features.Catalog.Governance;

namespace SouqSmart.API.Controllers;

/// <summary>The one compatibility read: a missing rule is `Unknown`, never an inferred answer.</summary>
[ApiController]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.CatalogRead)]
[Route("api/v1/compatibility")]
public sealed class CompatibilityController(IMediator mediator) : ControllerBase
{
    [HttpPost("check")]
    [ProducesResponseType(typeof(CompatibilityResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CompatibilityResultDto>> Check(
        CheckCompatibilityRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new CheckCompatibilityQuery(request.SourceProductId, request.TargetProductId),
            cancellationToken));
}

public sealed record CheckCompatibilityRequest(Guid SourceProductId, Guid TargetProductId);
