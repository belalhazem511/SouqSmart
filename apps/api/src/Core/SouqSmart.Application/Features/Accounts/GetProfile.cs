using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Accounts;

/// <summary>`GET /account/profile`. Own row only (INV-07).</summary>
public sealed record GetProfileQuery : IRequirePermission, IRequest<ProfileDto>
{
    public string Permission => Permissions.ProfileRead;
}

public sealed class GetProfileHandler(
    IIdentityStore store,
    ICallerContextAccessor callerAccessor) : IRequestHandler<GetProfileQuery, ProfileDto>
{
    public async Task<ProfileDto> Handle(GetProfileQuery request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller ?? throw new UnAuthorizedException();

        var user = await store.FindUserByIdAsync(caller.UserId, cancellationToken)
            ?? throw new NotFoundException();

        var customer = await store.FindCustomerProfileAsync(user.Id, cancellationToken);
        var business = await store.FindBusinessProfileAsync(user.Id, cancellationToken);

        return ProfileMapping.ToDto(user, customer, business);
    }
}

internal static class ProfileMapping
{
    internal static ProfileDto ToDto(
        Domain.Entities.UserAccount user,
        Domain.Entities.CustomerProfile? customer,
        Domain.Entities.BusinessProfile? business) =>
        new(
            user.Id,
            user.Email,
            user.DisplayName,
            user.Phone,
            user.PreferredLanguage,
            user.AccountType.ToString(),
            customer is null
                ? null
                : new CustomerProfileDto(customer.FullNameAr, customer.FullNameEn, customer.BirthDate),
            business is null
                ? null
                : new BusinessProfileDto(
                    business.LegalNameAr,
                    business.LegalNameEn,
                    business.TaxRegistrationNumber,
                    business.Industry,
                    business.VerificationStatus),
            user.CreatedAt);
}
