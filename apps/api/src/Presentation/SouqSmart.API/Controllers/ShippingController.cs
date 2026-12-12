using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.Application.Features.Orders;

namespace SouqSmart.API.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class ShippingController(IMediator mediator) : ControllerBase
{
    [HttpGet("shipping/areas")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<string>>> Areas(CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetShippingAreasQuery(), cancellationToken));

    [HttpGet("shipments/{id:guid}/tracking")]
    [Authorize]
    public async Task<ActionResult<ShipmentTrackingDto>> Tracking(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetShipmentTrackingQuery(id), cancellationToken));
}