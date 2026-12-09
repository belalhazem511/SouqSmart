using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.Application.Features.Accounts;
using SouqSmart.Application.Features.Addresses;

namespace SouqSmart.API.Controllers;

/// <summary>Profile, role switch, deactivation and the four address routes of S1.</summary>
[ApiController]
[Authorize]
[Route("api/v1/account")]
public sealed class AccountController(IMediator mediator) : ControllerBase
{
    [HttpGet("profile")]
    [ProducesResponseType(typeof(ProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProfileDto>> GetProfile(CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetProfileQuery(), cancellationToken));

    [HttpPatch("profile")]
    [ProducesResponseType(typeof(ProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProfileDto>> UpdateProfile(UpdateProfileRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new UpdateProfileCommand(
                request.DisplayName,
                request.FirstName,
                request.LastName,
                request.Phone,
                request.PreferredLocale,
                request.Customer?.FullNameAr,
                request.Customer?.FullNameEn,
                request.Customer?.BirthDate,
                request.Business?.CompanyNameAr,
                request.Business?.CompanyNameEn,
                request.Business?.TaxId,
                request.Business?.Industry),
            cancellationToken));

    [HttpPost("switch-role")]
    public async Task<ActionResult<SwitchRoleResult>> SwitchRole(SwitchRoleRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new SwitchRoleCommand(request.Role, request.CompanyId), cancellationToken));

    [HttpPost("deactivate")]
    public async Task<IActionResult> Deactivate(DeactivateRequest? request, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeactivateAccountCommand(request?.Reason), cancellationToken);
        return NoContent();
    }

    [HttpGet("addresses")]
    [ProducesResponseType(typeof(IReadOnlyList<AddressDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AddressDto>>> ListAddresses(CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ListAddressesQuery(), cancellationToken));

    [HttpPost("addresses")]
    [ProducesResponseType(typeof(AddressDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<AddressDto>> CreateAddress(CreateAddressRequest request, CancellationToken cancellationToken)
    {
        var address = await mediator.Send(
            new CreateAddressCommand(
                request.Label,
                request.RecipientName,
                request.Phone,
                request.Governorate,
                request.City,
                request.Line1,
                request.District,
                request.Line2,
                request.Building,
                request.Floor,
                request.Apartment,
                request.PostalCode,
                request.SetAsDefault ?? false),
            cancellationToken);

        return Created($"/api/v1/account/addresses/{address.Id}", address);
    }

    [HttpPatch("addresses/{id:guid}")]
    [ProducesResponseType(typeof(AddressDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AddressDto>> UpdateAddress(Guid id, UpdateAddressRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new UpdateAddressCommand(
                id,
                request.Label,
                request.RecipientName,
                request.Phone,
                request.Governorate,
                request.City,
                request.Line1,
                request.District,
                request.Line2,
                request.Building,
                request.Floor,
                request.Apartment,
                request.PostalCode,
                request.SetAsDefault),
            cancellationToken));

    [HttpDelete("addresses/{id:guid}")]
    public async Task<IActionResult> DeleteAddress(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeleteAddressCommand(id), cancellationToken);
        return NoContent();
    }
}

public sealed record SwitchRoleRequest(string Role, Guid? CompanyId);

public sealed record DeactivateRequest(string? Reason);

public sealed record CustomerProfileInput(string? FullNameAr, string? FullNameEn, DateOnly? BirthDate);

public sealed record BusinessProfileInput(string? CompanyNameAr, string? CompanyNameEn, string? TaxId, string? Industry);

public sealed record UpdateProfileRequest(
    string? DisplayName,
    string? FirstName,
    string? LastName,
    string? Phone,
    string? PreferredLocale,
    CustomerProfileInput? Customer,
    BusinessProfileInput? Business);

public sealed record CreateAddressRequest(
    string Label,
    string RecipientName,
    string Phone,
    string Governorate,
    string City,
    string Line1,
    string? District,
    string? Line2,
    string? Building,
    string? Floor,
    string? Apartment,
    string? PostalCode,
    bool? SetAsDefault);

public sealed record UpdateAddressRequest(
    string? Label,
    string? RecipientName,
    string? Phone,
    string? Governorate,
    string? City,
    string? Line1,
    string? District,
    string? Line2,
    string? Building,
    string? Floor,
    string? Apartment,
    string? PostalCode,
    bool? SetAsDefault);
