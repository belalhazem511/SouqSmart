using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Companies;

namespace SouqSmart.API.Controllers;

/// <summary>`GET /companies` and `GET /companies/:id`. Anonymous, approved companies only.</summary>
[ApiController]
[AllowAnonymous]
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
}
