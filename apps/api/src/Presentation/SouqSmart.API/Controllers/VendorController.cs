using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Features.Catalog.Offers;
using SouqSmart.Application.Features.Companies;

namespace SouqSmart.API.Controllers;

/// <summary>
/// The vendor routes. The company is always the one on the session (A-6); no route accepts a
/// company id, so a caller cannot act for another company (INV-03).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/vendor")]
public sealed class VendorController(IMediator mediator) : ControllerBase
{
    /// <summary>Pause or resume selling (A-2). A paused company keeps its rows but sells nothing.</summary>
    [HttpPatch("selling-status")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    [ProducesResponseType(typeof(SellingStatusDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SellingStatusDto>> SetSellingStatus(
        SetSellingStatusRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new SetSellingStatusCommand(request.SellingPaused), cancellationToken));

    [HttpGet("profile")]
    [ProducesResponseType(typeof(VendorCompanyDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<VendorCompanyDto>> GetProfile(CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetVendorProfileQuery(), cancellationToken));

    [HttpPatch("profile")]
    [ProducesResponseType(typeof(VendorCompanyDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<VendorCompanyDto>> UpdateProfile(
        UpdateVendorProfileRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new UpdateVendorProfileCommand(
                request.NameAr,
                request.NameEn,
                request.DescriptionAr,
                request.DescriptionEn,
                request.LogoFileAssetId,
                request.CoverFileAssetId,
                request.Phone,
                request.Email,
                request.Website,
                request.WorkingHours,
                request.Governorate,
                request.City,
                request.AddressLine1,
                request.CompanyTypeId),
            cancellationToken));

    [HttpPost("documents")]
    [ProducesResponseType(typeof(DocumentDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<DocumentDto>> SubmitDocument(
        SubmitDocumentRequest request,
        CancellationToken cancellationToken)
    {
        var document = await mediator.Send(
            new SubmitCompanyDocumentCommand(request.Type, request.FileAssetId, request.ExpiresAt),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, document);
    }

    [HttpPost("application")]
    [ProducesResponseType(typeof(ApplicationStatusDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApplicationStatusDto>> SubmitApplication(
        SubmitApplicationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new SubmitCompanyApplicationCommand(request.ConfirmAccuracy), cancellationToken));

    /// <summary>Accepted PA-03: `Rejected → Draft`, so the vendor can edit and submit again.</summary>
    [HttpPost("application/reopen")]
    [ProducesResponseType(typeof(ApplicationStatusDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApplicationStatusDto>> ReopenApplication(CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ReopenCompanyApplicationCommand(), cancellationToken));
}

public sealed record UpdateVendorProfileRequest(
    string? NameAr,
    string? NameEn,
    string? DescriptionAr,
    string? DescriptionEn,
    Guid? LogoFileAssetId,
    Guid? CoverFileAssetId,
    string? Phone,
    string? Email,
    string? Website,
    string? WorkingHours,
    string? Governorate,
    string? City,
    string? AddressLine1,
    Guid? CompanyTypeId);

public sealed record SubmitDocumentRequest(string Type, Guid FileAssetId, DateOnly? ExpiresAt);

public sealed record SubmitApplicationRequest(bool ConfirmAccuracy);
