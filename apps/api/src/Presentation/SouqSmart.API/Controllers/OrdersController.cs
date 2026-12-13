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
[Route("api/v1/orders")]
public sealed class OrdersController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PaginatedResponse<OrderSummaryDto>>> List(
        [FromQuery] string? status, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] string? query, [FromQuery] string? sort,
        [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(new ListOrdersQuery(status, from, to, query, sort, pageIndex, pageSize), cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderDetailDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetOrderQuery(id), cancellationToken));

    [HttpPost("{id:guid}/cancel")]
    [EnableRateLimiting(RateLimitPolicies.OrderWrite)]
    public async Task<ActionResult<OrderDetailDto>> Cancel(Guid id, CancelOrderRequest? request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CancelOrderCommand(id, request?.Reason), cancellationToken));

    [HttpGet("{id:guid}/tracking")]
    public async Task<ActionResult<OrderTrackingDto>> Tracking(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new OrderTrackingQuery(id), cancellationToken));

    [HttpGet("{id:guid}/invoices")]
    public async Task<ActionResult<PaginatedResponse<SouqSmart.Application.Features.Finance.InvoiceDto>>> Invoices(
        Guid id,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new SouqSmart.Application.Features.Finance.GetOrderInvoicesQuery(id, pageIndex, pageSize),
            cancellationToken));
}

public sealed record CancelOrderRequest(string? Reason);