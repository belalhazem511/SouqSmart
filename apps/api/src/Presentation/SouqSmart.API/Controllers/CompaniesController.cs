using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Application.Features.Companies;

namespace SouqSmart.API.Controllers;

/// <summary>`GET /companies` and `GET /companies/:id`. Anonymous, approved companies only.</summary>
[ApiController]
[AllowAnonymous]
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting(SouqSmart.API.Security.RateLimiting.RateLimitPolicies.CatalogRead)]
[Route("api/v1/companies")]
public sealed class CompaniesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PaginatedResponse<CompanySummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<CompanySummaryDto>>> List(
        [FromQuery] string? q,
        [FromQuery] Guid? companyTypeId,
        [FromQuery] bool verifiedOnly = false,
        [FromQuery] string sort = "rating",
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListPublicCompaniesQuery(q, companyTypeId, verifiedOnly, sort, pageIndex, pageSize),
            cancellationToken));

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(CompanyDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CompanyDetailDto>> Get(string id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetPublicCompanyQuery(id), cancellationToken));

    /// <summary>The published products a publicly visible company submitted (S3's cross-slice read).</summary>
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
            new ListCompanyProductsQuery(
                id,
                q,
                categoryId,
                sort,
                cursor,
                limit,
                TrackedQuery.Parameters(Request)),
            cancellationToken));
}
