using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Features.Quotations;

namespace SouqSmart.API.Controllers;

/// <summary>Public read-only reference data for the quotation wizard; cached publicly for 5 minutes.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/v1")]
public sealed class QuotationReferenceController(IMediator mediator) : ControllerBase
{
    [HttpGet("property-types")]
    [EnableRateLimiting(RateLimitPolicies.CatalogRead)]
    [ProducesResponseType(typeof(IReadOnlyList<QuotationPropertyTypeDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<QuotationPropertyTypeDto>>> PropertyTypes(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "public, max-age=300";
        return Ok(await mediator.Send(new ListPropertyTypesQuery(), cancellationToken));
    }

    [HttpGet("room-types")]
    [EnableRateLimiting(RateLimitPolicies.CatalogRead)]
    [ProducesResponseType(typeof(IReadOnlyList<QuotationRoomTypeDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<QuotationRoomTypeDto>>> RoomTypes(
        [FromQuery] Guid? propertyTypeId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "public, max-age=300";
        return Ok(await mediator.Send(new ListRoomTypesQuery(propertyTypeId), cancellationToken));
    }
}
