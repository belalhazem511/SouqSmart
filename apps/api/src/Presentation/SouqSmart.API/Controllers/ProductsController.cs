using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog;

namespace SouqSmart.API.Controllers;

/// <summary>
/// Public catalog reads (S3): browse, detail, variants and comparison. Every route is
/// anonymous; only published products in a visible category are reachable.
/// </summary>
[ApiController]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.CatalogRead)]
[Route("api/v1/products")]
public sealed class ProductsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(CursorPage<ProductCardDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<CursorPage<ProductCardDto>>> List(
        [FromQuery] string? q,
        [FromQuery] Guid? categoryId,
        [FromQuery] string[]? brandIds,
        [FromQuery] string? sort,
        [FromQuery] string? cursor,
        [FromQuery] int limit = CatalogFiltering.DefaultLimit,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListProductsQuery(
                q,
                categoryId,
                brandIds ?? [],
                CompanyId: null,
                sort,
                cursor,
                limit,
                TrackedQuery.Parameters(Request)),
            cancellationToken));

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ProductDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProductDetailDto>> Get(string id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetProductQuery(id), cancellationToken));

    [HttpGet("{id}/variants")]
    [ProducesResponseType(typeof(VariantDto[]), StatusCodes.Status200OK)]
    public async Task<ActionResult<VariantDto[]>> Variants(
        string id,
        [FromQuery] bool? inStock,
        [FromQuery] string[]? attributeValueIds,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new ListProductVariantsQuery(id, inStock, attributeValueIds ?? []),
            cancellationToken));

    /// <summary>A read that carries its id list in the body, because 2–4 ids do not fit a query string well.</summary>
    [HttpPost("compare")]
    [EnableRateLimiting(RateLimitPolicies.CatalogSearch)]
    [ProducesResponseType(typeof(CompareResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CompareResultDto>> Compare(
        [FromBody] CompareRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CompareProductsQuery(request.ProductIds), cancellationToken));
}

public sealed record CompareRequest(Guid[] ProductIds);
