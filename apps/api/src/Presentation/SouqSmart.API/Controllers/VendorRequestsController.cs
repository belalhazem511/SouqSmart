using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Features.Catalog.Governance;

namespace SouqSmart.API.Controllers;

/// <summary>The two vendor request routes. A request never creates the brand or category itself.</summary>
[ApiController]
[Authorize]
[EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
[Route("api/v1/vendor")]
public sealed class VendorRequestsController(IMediator mediator) : ControllerBase
{
    /// <summary>Idempotent per open request: a repeated pending request returns `200`, not a second row.</summary>
    [HttpPost("brand-requests")]
    [ProducesResponseType(typeof(BrandRequestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(BrandRequestDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BrandRequestDto>> CreateBrandRequest(
        CreateBrandRequestBody request,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new CreateBrandRequestCommand(request.NameAr, request.NameEn, request.LogoFileAssetId, request.Website, request.Note),
            cancellationToken);

        return result.Created
            ? StatusCode(StatusCodes.Status201Created, result.Dto)
            : Ok(result.Dto);
    }

    [HttpPost("category-requests")]
    [ProducesResponseType(typeof(CategoryRequestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(CategoryRequestDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CategoryRequestDto>> CreateCategoryRequest(
        CreateCategoryRequestBody request,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new CreateCategoryRequestCommand(
                request.NameAr,
                request.NameEn,
                request.ParentCategoryId,
                request.DescriptionAr,
                request.DescriptionEn,
                request.IconFileAssetId,
                request.Note),
            cancellationToken);

        return result.Created
            ? StatusCode(StatusCodes.Status201Created, result.Dto)
            : Ok(result.Dto);
    }
}

public sealed record CreateBrandRequestBody(
    string NameAr,
    string NameEn,
    Guid? LogoFileAssetId,
    string? Website,
    string? Note);

public sealed record CreateCategoryRequestBody(
    string NameAr,
    string NameEn,
    Guid? ParentCategoryId,
    string? DescriptionAr,
    string? DescriptionEn,
    Guid? IconFileAssetId,
    string? Note);
