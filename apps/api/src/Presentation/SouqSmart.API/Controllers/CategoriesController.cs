using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.Application.Features.Catalog;

namespace SouqSmart.API.Controllers;

/// <summary>`GET /categories` and `GET /categories/:id/attributes` — the public browse metadata.</summary>
[ApiController]
[AllowAnonymous]
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting(SouqSmart.API.Security.RateLimiting.RateLimitPolicies.CatalogRead)]
[Route("api/v1/categories")]
public sealed class CategoriesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(CategoryTreeDto[]), StatusCodes.Status200OK)]
    public async Task<ActionResult<CategoryTreeDto[]>> List(
        [FromQuery] Guid? parentId,
        [FromQuery] int depth = 2,
        [FromQuery] bool includeCounts = true,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(new ListCategoriesQuery(parentId, depth, includeCounts), cancellationToken));

    [HttpGet("{id}/attributes")]
    [ProducesResponseType(typeof(CategoryAttributeDto[]), StatusCodes.Status200OK)]
    public async Task<ActionResult<CategoryAttributeDto[]>> Attributes(
        string id,
        [FromQuery] bool includeValues = false,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(new GetCategoryAttributesQuery(id, includeValues), cancellationToken));
}
