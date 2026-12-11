using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog;

namespace SouqSmart.API.Controllers;

/// <summary>`GET /brands` (offset paged, OD-20) and `GET /brands/:id/products` (cursor paged).</summary>
[ApiController]
[AllowAnonymous]
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting(SouqSmart.API.Security.RateLimiting.RateLimitPolicies.CatalogRead)]
[Route("api/v1/brands")]
public sealed class BrandsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PaginatedResponse<BrandDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<BrandDto>>> List(
        [FromQuery] string? q,
        [FromQuery] string? letter,
        [FromQuery] string sort = "name",
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListBrandsQuery(q, letter, sort, pageIndex, pageSize),
            cancellationToken));

    [HttpGet("{id}/products")]
    [ProducesResponseType(typeof(CursorPage<ProductCardDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<CursorPage<ProductCardDto>>> Products(
        string id,
        [FromQuery] string? q,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? sort,
        [FromQuery] string? cursor,
        [FromQuery] int limit = CatalogFiltering.DefaultLimit,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListBrandProductsQuery(
                id,
                q,
                categoryId,
                sort,
                cursor,
                limit,
                TrackedQuery.Parameters(Request)),
            cancellationToken));
}
