using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.Application.Features.Quotations;

namespace SouqSmart.API.Controllers;

/// <summary>PA-22: admin assigns companies to a quotation. Permission and 2FA follow the admin rules.</summary>
[ApiController]
[Authorize]
[Route("api/v1/admin/quotations")]
public sealed class AdminQuotationsController(IMediator mediator) : ControllerBase
{
    [HttpPost("{id:guid}/assign")]
    [ProducesResponseType(typeof(QuotationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<QuotationDetailDto>> Assign(
        Guid id,
        AssignQuotationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new AssignQuotationCommand(id, request.CompanyIds), cancellationToken));
}

public sealed record AssignQuotationRequest(IReadOnlyList<Guid>? CompanyIds);
