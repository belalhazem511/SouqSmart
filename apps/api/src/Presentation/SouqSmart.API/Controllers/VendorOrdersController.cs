using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Orders;

namespace SouqSmart.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/vendor/orders")]
public sealed class VendorOrdersController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PaginatedResponse<VendorOrderSummaryDto>>> List(
        [FromQuery] string? status, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] string? query, [FromQuery] string? sort,
        [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(new ListVendorOrdersQuery(status, from, to, query, sort, pageIndex, pageSize), cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<VendorOrderSummaryDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetVendorOrderQuery(id), cancellationToken));

    [HttpPatch("{id:guid}/status")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    public async Task<ActionResult<VendorOrderSummaryDto>> UpdateStatus(Guid id, UpdateVendorOrderStatusRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new UpdateVendorOrderStatusCommand(id, request.Status, request.Reason), cancellationToken));
}

public sealed record UpdateVendorOrderStatusRequest(string Status, string? Reason);