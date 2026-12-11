using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Companies;

namespace SouqSmart.API.Controllers;

/// <summary>The five company routes of the admin contract. Permission checks live in the handlers.</summary>
[ApiController]
[Authorize]
[Route("api/v1/admin/companies")]
public sealed class AdminCompaniesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PaginatedResponse<AdminCompanyDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<AdminCompanyDto>>> List(
        [FromQuery] string[]? status,
        [FromQuery] Guid? companyTypeId,
        [FromQuery] string? q,
        [FromQuery] bool awaitingReview = false,
        [FromQuery] string sort = "submittedAt",
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListAdminCompaniesQuery(status ?? [], companyTypeId, q, awaitingReview, sort, pageIndex, pageSize),
            cancellationToken));

    [HttpPost]
    [ProducesResponseType(typeof(AdminCompanyDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<AdminCompanyDto>> Create(
        AdminCreateCompanyRequest request,
        CancellationToken cancellationToken)
    {
        var company = await mediator.Send(
            new CreateCompanyCommand(
                request.NameAr,
                request.NameEn,
                request.DescriptionAr,
                request.DescriptionEn,
                request.CompanyTypeId,
                request.Email,
                request.Phone,
                request.Website,
                request.TaxRegistrationNumber,
                request.CommercialRegisterNumber,
                request.OwnerUserId,
                request.SkipApplication),
            cancellationToken);

        return Created($"/api/v1/admin/companies/{company.Id}", company);
    }

    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType(typeof(AdminCompanyDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminCompanyDto>> Approve(
        Guid id,
        ApproveCompanyRequest? request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new ApproveCompanyCommand(id, request?.Note, request?.AcceptedDocuments),
            cancellationToken));

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType(typeof(AdminCompanyDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminCompanyDto>> Reject(
        Guid id,
        RejectCompanyRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new RejectCompanyCommand(id, request.ReasonCode, request.ReasonAr, request.ReasonEn, request.AllowResubmit),
            cancellationToken));

    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType(typeof(AdminCompanyDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminCompanyDto>> SetStatus(
        Guid id,
        SetCompanyStatusRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new SetCompanyStatusCommand(id, request.Action, request.Reason, request.NotifyVendor),
            cancellationToken));
}

public sealed record AdminCreateCompanyRequest(
    string NameAr,
    string NameEn,
    string? DescriptionAr,
    string? DescriptionEn,
    Guid CompanyTypeId,
    string Email,
    string Phone,
    string? Website,
    string? TaxRegistrationNumber,
    string? CommercialRegisterNumber,
    Guid OwnerUserId,
    bool? SkipApplication);

public sealed record ApproveCompanyRequest(string? Note, IReadOnlyCollection<Guid>? AcceptedDocuments);

public sealed record RejectCompanyRequest(
    string ReasonCode,
    string ReasonAr,
    string ReasonEn,
    bool? AllowResubmit);

public sealed record SetCompanyStatusRequest(string Action, string Reason, bool? NotifyVendor);
