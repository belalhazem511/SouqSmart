using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Installations;

namespace SouqSmart.API.Controllers;

/// <summary>The customer installation routes. Permissions, ownership and transitions are checked in the handlers.</summary>
[ApiController]
[Authorize]
[Route("api/v1/installations")]
public sealed class InstallationsController(IMediator mediator) : ControllerBase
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
            new ListInstallationsQuery(status ?? [], createdFrom, createdTo, sort, pageIndex, pageSize),
            cancellationToken));

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.InstallationCreate)]
    [ProducesResponseType(typeof(InstallationDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(InstallationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InstallationDetailDto>> Create(
        CreateInstallationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new CreateInstallationCommand(
                request.OrderId,
                request.OrderItemIds,
                request.AddressId,
                request.Address is null
                    ? null
                    : new InstallationInlineAddressInput(
                        request.Address.Label,
                        request.Address.RecipientName,
                        request.Address.Phone,
                        request.Address.Governorate,
                        request.Address.City,
                        request.Address.District,
                        request.Address.StreetLine1,
                        request.Address.StreetLine2,
                        request.Address.BuildingNumber,
                        request.Address.Floor,
                        request.Address.Apartment,
                        request.Address.PostalCode),
                MapWindows(request.PreferredWindows),
                request.Contact is null
                    ? null
                    : new InstallationContactInput(request.Contact.Name, request.Contact.Phone),
                request.Notes,
                request.AccessNotes),
            cancellationToken);

        return result.Created
            ? StatusCode(StatusCodes.Status201Created, result.Detail)
            : Ok(result.Detail);
    }

    [HttpGet("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    [ProducesResponseType(typeof(InstallationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InstallationDetailDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetInstallationQuery(id), cancellationToken));

    [HttpPost("{id:guid}/reschedule")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    [ProducesResponseType(typeof(InstallationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InstallationDetailDto>> Reschedule(
        Guid id,
        RescheduleInstallationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new RescheduleInstallationCommand(id, MapWindows(request.PreferredWindows), request.Reason),
            cancellationToken));

    [HttpPost("{id:guid}/confirm")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    [ProducesResponseType(typeof(InstallationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InstallationDetailDto>> Confirm(
        Guid id,
        ConfirmInstallationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new ConfirmInstallationCommand(
                id,
                request.Satisfied,
                request.Rating,
                request.Comment,
                request.SignatureFileAssetId,
                request.Photos),
            cancellationToken));

    private static IReadOnlyList<PreferredWindowInput>? MapWindows(IReadOnlyList<PreferredWindowRequest>? windows) =>
        windows?.Select(window => new PreferredWindowInput(window.Date, window.From, window.To)).ToArray();
}

public sealed record PreferredWindowRequest(DateOnly Date, TimeOnly From, TimeOnly To);

public sealed record InstallationInlineAddressRequest(
    string? Label,
    string? RecipientName,
    string? Phone,
    string? Governorate,
    string? City,
    string? District,
    string? StreetLine1,
    string? StreetLine2,
    string? BuildingNumber,
    string? Floor,
    string? Apartment,
    string? PostalCode);

public sealed record InstallationContactRequest(string? Name, string? Phone);

public sealed record CreateInstallationRequest(
    Guid OrderId,
    IReadOnlyList<Guid>? OrderItemIds,
    Guid? AddressId,
    InstallationInlineAddressRequest? Address,
    IReadOnlyList<PreferredWindowRequest>? PreferredWindows,
    InstallationContactRequest? Contact,
    string? Notes,
    string? AccessNotes);

public sealed record RescheduleInstallationRequest(
    IReadOnlyList<PreferredWindowRequest>? PreferredWindows,
    string? Reason);

public sealed record ConfirmInstallationRequest(
    bool Satisfied,
    int? Rating,
    string? Comment,
    Guid? SignatureFileAssetId,
    IReadOnlyList<Guid>? Photos);
