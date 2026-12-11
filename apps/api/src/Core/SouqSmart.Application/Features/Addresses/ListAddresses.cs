using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Features.Accounts;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Addresses;

/// <summary>`GET /account/addresses`. Own addresses only, default first (INV-07).</summary>
public sealed record ListAddressesQuery : IRequirePermission, IRequest<IReadOnlyList<AddressDto>>
{
    public string Permission => Permissions.AddressRead;
}

public sealed class ListAddressesHandler(
    IIdentityStore identityStore,
    IAccountStore accountStore,
    ICallerContextAccessor callerAccessor) : IRequestHandler<ListAddressesQuery, IReadOnlyList<AddressDto>>
{
    public async Task<IReadOnlyList<AddressDto>> Handle(ListAddressesQuery request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller ?? throw new UnAuthorizedException();
        var profileId = await AccountContext.ResolveProfileIdAsync(identityStore, caller.UserId, cancellationToken);

        var addresses = await accountStore.ListAddressesAsync(profileId, cancellationToken);

        return addresses
            .OrderByDescending(address => address.IsDefaultShipping)
            .ThenByDescending(address => address.CreatedAt)
            .Select(AddressMapping.ToDto)
            .ToArray();
    }
}

internal static class AccountContext
{
    internal static async Task<Guid> ResolveProfileIdAsync(
        IIdentityStore store,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var profile = await store.FindCustomerProfileAsync(userId, cancellationToken)
            ?? throw new NotFoundException();

        return profile.Id;
    }
}

internal static class AddressMapping
{
    internal static AddressDto ToDto(Domain.Entities.Address address) =>
        new(
            address.Id,
            address.Label,
            address.RecipientName,
            address.Phone,
            address.CountryCode,
            address.Governorate,
            address.City,
            address.District,
            address.StreetLine1,
            address.StreetLine2,
            address.BuildingNumber,
            address.Floor,
            address.Apartment,
            address.PostalCode,
            address.IsDefaultShipping,
            address.CreatedAt);
}
