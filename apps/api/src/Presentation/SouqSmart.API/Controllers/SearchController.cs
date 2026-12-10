using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Features.Catalog;

namespace SouqSmart.API.Controllers;

/// <summary>`GET /search` — products, brands and categories for one normalized query.</summary>
[ApiController]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.CatalogSearch)]
[Route("api/v1/search")]
public sealed class SearchController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(SearchResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SearchResultDto>> Search(
        [FromQuery] string? q,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? sort,
        [FromQuery] string? cursor,
        [FromQuery] int limit = CatalogFiltering.DefaultLimit,
        [FromQuery] string type = "all",
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new SearchQuery(
                q,
                type,
                categoryId,
                sort,
                cursor,
                limit,
                TrackedQuery.Parameters(Request)),
            cancellationToken));
}
