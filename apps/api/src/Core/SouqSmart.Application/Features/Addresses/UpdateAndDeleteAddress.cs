using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Features.Accounts;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Addresses;

public sealed record UpdateAddressCommand(
    Guid Id,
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
    bool? SetAsDefault) : IRequirePermission, IRequest<AddressDto>
{
    public string Permission => Permissions.AddressWrite;
}

public sealed class UpdateAddressValidator : AbstractValidator<UpdateAddressCommand>
{
    public UpdateAddressValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Label).MaximumLength(50);
        RuleFor(x => x.RecipientName).MaximumLength(200);
        RuleFor(x => x.Phone).MaximumLength(32);
        RuleFor(x => x.Governorate).MaximumLength(100);
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.Line1).MaximumLength(300);
        RuleFor(x => x.District).MaximumLength(100);
        RuleFor(x => x.Line2).MaximumLength(300);
        RuleFor(x => x.Building).MaximumLength(20);
        RuleFor(x => x.Floor).MaximumLength(20);
        RuleFor(x => x.Apartment).MaximumLength(20);
        RuleFor(x => x.PostalCode).MaximumLength(20);
    }
}

public sealed class UpdateAddressHandler(
    IIdentityStore identityStore,
    IAccountStore accountStore,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<UpdateAddressCommand, AddressDto>
{
    public async Task<AddressDto> Handle(UpdateAddressCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;
        var profileId = await AccountContext.ResolveProfileIdAsync(identityStore, caller.UserId, cancellationToken);

        // Another user's address is indistinguishable from a missing one (INV-07).
        var address = await accountStore.FindAddressAsync(profileId, request.Id, cancellationToken)
            ?? throw new NotFoundException();

        address.Update(
            request.Label ?? address.Label,
            request.RecipientName ?? address.RecipientName,
            request.Phone ?? address.Phone,
            request.Governorate ?? address.Governorate,
            request.City ?? address.City,
            request.Line1 ?? address.StreetLine1,
            now,
            request.District ?? address.District,
            request.Line2 ?? address.StreetLine2,
            request.Building ?? address.BuildingNumber,
            request.Floor ?? address.Floor,
            request.Apartment ?? address.Apartment,
            request.PostalCode ?? address.PostalCode);

        if (request.SetAsDefault == true)
        {
            await accountStore.ClearOtherDefaultsAsync(profileId, now, cancellationToken);
            address.MakeDefaultShipping(now, true);
        }

        accountStore.AddAudit(AuditLog.Record("AddressUpdated", nameof(Address), address.Id.ToString(), now, caller.UserId));
        await accountStore.SaveChangesAsync(cancellationToken);

        return AddressMapping.ToDto(address);
    }
}

public sealed record DeleteAddressCommand(Guid Id) : IRequirePermission, IRequest<Unit>
{
    public string Permission => Permissions.AddressWrite;
}

public sealed class DeleteAddressHandler(
    IIdentityStore identityStore,
    IAccountStore accountStore,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<DeleteAddressCommand, Unit>
{
    public async Task<Unit> Handle(DeleteAddressCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;
        var profileId = await AccountContext.ResolveProfileIdAsync(identityStore, caller.UserId, cancellationToken);

        var address = await accountStore.FindAddressAsync(profileId, request.Id, cancellationToken)
            ?? throw new NotFoundException();

        // Soft archive: historical orders keep their own snapshot.
        address.Archive(now);
        address.MakeDefaultShipping(now, false);

        accountStore.AddAudit(AuditLog.Record("AddressArchived", nameof(Address), address.Id.ToString(), now, caller.UserId));
        await accountStore.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
