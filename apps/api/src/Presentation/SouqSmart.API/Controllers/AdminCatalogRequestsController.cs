using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Governance;

namespace SouqSmart.API.Controllers;

/// <summary>The brand and category request queues (PA-15…PA-20): a decision creates the entity.</summary>
[ApiController]
[Authorize]
[Route("api/v1/admin")]
public sealed class AdminCatalogRequestsController(IMediator mediator) : ControllerBase
{
    [HttpGet("brand-requests")]
    [ProducesResponseType(typeof(PaginatedResponse<BrandRequestDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<BrandRequestDto>>> ListBrandRequests(
        [FromQuery] string[]? status,
        [FromQuery] string? q,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListBrandRequestsQuery(status ?? [], q, pageIndex, pageSize),
            cancellationToken));

    [HttpPost("brand-requests/{id:guid}/approve")]
    [ProducesResponseType(typeof(BrandRequestDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BrandRequestDto>> ApproveBrandRequest(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ApproveBrandRequestCommand(id), cancellationToken));

    [HttpPost("brand-requests/{id:guid}/reject")]
    [ProducesResponseType(typeof(BrandRequestDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BrandRequestDto>> RejectBrandRequest(
        Guid id,
        RejectCatalogRequestBody request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new RejectBrandRequestCommand(id, request.Reason), cancellationToken));

    [HttpGet("category-requests")]
    [ProducesResponseType(typeof(PaginatedResponse<CategoryRequestDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<CategoryRequestDto>>> ListCategoryRequests(
        [FromQuery] string[]? status,
        [FromQuery] string? q,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListCategoryRequestsQuery(status ?? [], q, pageIndex, pageSize),
            cancellationToken));

    [HttpPost("category-requests/{id:guid}/approve")]
    [ProducesResponseType(typeof(CategoryRequestDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CategoryRequestDto>> ApproveCategoryRequest(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ApproveCategoryRequestCommand(id), cancellationToken));

    [HttpPost("category-requests/{id:guid}/reject")]
    [ProducesResponseType(typeof(CategoryRequestDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CategoryRequestDto>> RejectCategoryRequest(
        Guid id,
        RejectCatalogRequestBody request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new RejectCategoryRequestCommand(id, request.Reason), cancellationToken));
}

public sealed record RejectCatalogRequestBody(string Reason);
