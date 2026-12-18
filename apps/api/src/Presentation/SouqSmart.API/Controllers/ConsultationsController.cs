using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Consultations;

namespace SouqSmart.API.Controllers;

/// <summary>The customer consultation routes. Permissions and ownership are checked in the handlers.</summary>
[ApiController]
[Authorize]
[Route("api/v1/consultations")]
public sealed class ConsultationsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting(RateLimitPolicies.ConsultationWrite)]
    [ProducesResponseType(typeof(PaginatedResponse<ConsultationSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<ConsultationSummaryDto>>> List(
        [FromQuery] string[]? status,
        [FromQuery] DateTimeOffset? createdFrom,
        [FromQuery] DateTimeOffset? createdTo,
        [FromQuery] string? sort,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListConsultationsQuery(status ?? [], createdFrom, createdTo, sort, pageIndex, pageSize),
            cancellationToken));

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.ConsultationCreate)]
    [ProducesResponseType(typeof(ConsultationDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ConsultationDetailDto>> Create(
        CreateConsultationRequest request,
        CancellationToken cancellationToken)
    {
        var slots = request.PreferredSlots?
            .Select(slot => new ConsultationSlotInput(slot.Date, slot.From, slot.To))
            .ToArray();
        var detail = await mediator.Send(
            new CreateConsultationCommand(
                request.Topic,
                request.Description,
                request.PreferredChannel,
                slots,
                request.Contact is null
                    ? null
                    : new ConsultationContactInput(request.Contact.Name, request.Contact.Phone),
                request.AttachmentFileAssetIds),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, detail);
    }

    [HttpGet("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.ConsultationWrite)]
    [ProducesResponseType(typeof(ConsultationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConsultationDetailDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetConsultationQuery(id), cancellationToken));
}

public sealed record ConsultationSlotRequest(DateOnly Date, TimeOnly From, TimeOnly To);

public sealed record ConsultationContactRequest(string? Name, string? Phone);

public sealed record CreateConsultationRequest(
    string? Topic,
    string? Description,
    string? PreferredChannel,
    IReadOnlyList<ConsultationSlotRequest>? PreferredSlots,
    ConsultationContactRequest? Contact,
    IReadOnlyList<Guid>? AttachmentFileAssetIds);
