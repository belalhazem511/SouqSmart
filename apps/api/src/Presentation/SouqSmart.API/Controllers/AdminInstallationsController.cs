using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Installations;

namespace SouqSmart.API.Controllers;

/// <summary>PA-30 (admin queue) and PA-31 (assign a verified provider). Permission and 2FA follow the admin rules.</summary>
[ApiController]
[Authorize]
[Route("api/v1/admin/installations")]
public sealed class AdminInstallationsController(IMediator mediator) : ControllerBase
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
            new ListAdminInstallationsQuery(status ?? [], createdFrom, createdTo, sort, pageIndex, pageSize),
            cancellationToken));

    [HttpPost("{id:guid}/assign")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    [ProducesResponseType(typeof(InstallationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InstallationDetailDto>> Assign(
        Guid id,
        AssignInstallationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new AssignInstallationCommand(id, request.ServiceProviderId, request.ScheduledStart, request.ScheduledEnd),
            cancellationToken));
}

public sealed record AssignInstallationRequest(
    Guid ServiceProviderId,
    DateTimeOffset? ScheduledStart = null,
    DateTimeOffset? ScheduledEnd = null);
