using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Governance;

namespace SouqSmart.API.Controllers;

/// <summary>The product review routes of `contracts/admin.md`.</summary>
[ApiController]
[Authorize]
[Route("api/v1/admin/products")]
public sealed class AdminProductsController(IMediator mediator) : ControllerBase
{
    /// <summary>`awaitingReview=true` is the review queue; the list is also the catalog oversight view.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaginatedResponse<AdminProductDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<AdminProductDto>>> List(
        [FromQuery] string[]? status,
        [FromQuery] string[]? reviewStatus,
        [FromQuery] Guid? companyId,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? q,
        [FromQuery] bool awaitingReview = false,
        [FromQuery] string sort = "submittedAt",
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListAdminProductsQuery(
                status ?? [],
                reviewStatus ?? [],
                companyId,
                categoryId,
                q,
                awaitingReview,
                sort,
                pageIndex,
                pageSize),
            cancellationToken));

    /// <summary>Approving requires the revision id; a product that changed since is `409`.</summary>
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType(typeof(AdminProductDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminProductDto>> Approve(
        Guid id,
        ApproveProductRequest? request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new ApproveProductCommand(
                id,
                request?.ReviewRequestId ?? Guid.Empty,
                request?.Note,
                request?.PublishImmediately ?? true),
            cancellationToken));

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType(typeof(AdminProductDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminProductDto>> Reject(
        Guid id,
        RejectProductRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new RejectProductCommand(
                id,
                request.ReviewRequestId,
                request.ReasonCode,
                request.ReasonAr,
                request.ReasonEn,
                request.FieldPaths ?? []),
            cancellationToken));
}

public sealed record ApproveProductRequest(Guid? ReviewRequestId, string? Note, bool? PublishImmediately);

public sealed record RejectProductRequest(
    Guid ReviewRequestId,
    string ReasonCode,
    string ReasonAr,
    string ReasonEn,
    string[]? FieldPaths);
