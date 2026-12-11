using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Features.Accounts;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Addresses;

public sealed record CreateAddressCommand(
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
    bool SetAsDefault) : IRequirePermission, IRequest<AddressDto>
{
    public string Permission => Permissions.AddressWrite;
}

public sealed class CreateAddressValidator : AbstractValidator<CreateAddressCommand>
{
    public CreateAddressValidator()
    {
        RuleFor(x => x.Label).NotEmpty().MaximumLength(50);
        RuleFor(x => x.RecipientName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Governorate).NotEmpty().MaximumLength(100);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Line1).NotEmpty().MaximumLength(300);
        RuleFor(x => x.District).MaximumLength(100);
        RuleFor(x => x.Line2).MaximumLength(300);
        RuleFor(x => x.Building).MaximumLength(20);
        RuleFor(x => x.Floor).MaximumLength(20);
        RuleFor(x => x.Apartment).MaximumLength(20);
        RuleFor(x => x.PostalCode).MaximumLength(20);
    }
}

public sealed class CreateAddressHandler(
    IIdentityStore identityStore,
    IAccountStore accountStore,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<CreateAddressCommand, AddressDto>
{
    public async Task<AddressDto> Handle(CreateAddressCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;
        var profileId = await AccountContext.ResolveProfileIdAsync(identityStore, caller.UserId, cancellationToken);

        var address = Address.Create(
            profileId,
            request.Label,
            request.RecipientName,
            request.Phone,
            request.Governorate,
            request.City,
            request.Line1,
            now,
            request.District,
            request.Line2,
            request.Building,
            request.Floor,
            request.Apartment,
            request.PostalCode);

        var existing = await accountStore.ListAddressesAsync(profileId, cancellationToken);
        var makeDefault = request.SetAsDefault || existing.Count == 0;

        if (makeDefault)
        {
            // The partial unique index allows one default per owner.
            await accountStore.ClearOtherDefaultsAsync(profileId, now, cancellationToken);
            address.MakeDefaultShipping(now, true);
        }

        await accountStore.AddAddressAsync(address, cancellationToken);
        accountStore.AddAudit(AuditLog.Record("AddressCreated", nameof(Address), address.Id.ToString(), now, caller.UserId));
        await accountStore.SaveChangesAsync(cancellationToken);

        return AddressMapping.ToDto(address);
    }
}
