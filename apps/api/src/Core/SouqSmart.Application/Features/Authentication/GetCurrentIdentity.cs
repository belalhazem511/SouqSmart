using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Exceptions;

namespace SouqSmart.Application.Features.Authentication;

/// <summary>
/// `GET /auth/me`. Permissions are computed from the caller's current roles, so this is
/// also the read that proves Staff holds no admin capability (A-9).
/// </summary>
public sealed record GetCurrentIdentityQuery : IRequireAuthenticatedCaller, IRequest<IdentityDto>;

public sealed class GetCurrentIdentityHandler(
    IIdentityStore store,
    ICallerContextAccessor callerAccessor) : IRequestHandler<GetCurrentIdentityQuery, IdentityDto>
{
    public async Task<IdentityDto> Handle(GetCurrentIdentityQuery request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller ?? throw new UnAuthorizedException();

        var user = await store.FindUserByIdAsync(caller.UserId, cancellationToken)
            ?? throw new UnAuthorizedException();

        if (!user.IsActive)
        {
            throw new BusinessRuleException(Domain.Localization.ErrorCodes.AccountSuspended);
        }

        return LoginHandler.BuildIdentity(user, caller.Roles, caller.ActiveRole);
    }
}
