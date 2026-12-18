using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Installations;

namespace SouqSmart.API.Controllers;

/// <summary>
/// PA-32..PA-35: the provider's own assignments and visit transitions. Every route scopes to the
/// provider linked to the caller; another provider's request does not exist (404, INV-62).
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/provider/installations")]
public sealed class ProviderInstallationsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    [ProducesResponseType(typeof(PaginatedResponse<InstallationSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<InstallationSummaryDto>>> List(
        [FromQuery] string[]? status,
        [FromQuery] DateTimeOffset? createdFrom,
        [FromQuery] DateTimeOffset? createdTo,
        [FromQuery] string? sort,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListProviderInstallationsQuery(status ?? [], createdFrom, createdTo, sort, pageIndex, pageSize),
            cancellationToken));

    [HttpPost("{id:guid}/start")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    [ProducesResponseType(typeof(InstallationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InstallationDetailDto>> Start(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new StartInstallationCommand(id), cancellationToken));

    [HttpPost("{id:guid}/complete")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    [ProducesResponseType(typeof(InstallationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InstallationDetailDto>> Complete(
        Guid id,
        CompleteInstallationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new CompleteInstallationCommand(id, request.EvidenceFileId, request.Notes, request.TechnicianName),
            cancellationToken));

    [HttpPost("{id:guid}/fail")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    [ProducesResponseType(typeof(InstallationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InstallationDetailDto>> Fail(
        Guid id,
        FailInstallationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new FailInstallationCommand(id, request.Reason), cancellationToken));
}

public sealed record CompleteInstallationRequest(
    Guid EvidenceFileId,
    string? Notes = null,
    string? TechnicianName = null);

public sealed record FailInstallationRequest(string? Reason);
