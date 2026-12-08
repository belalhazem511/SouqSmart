using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Accounts;

/// <summary>
/// `POST /account/deactivate`. Soft only: no hard delete (OD-04 erasure policy is open).
/// Deactivation ends every session of the user.
/// </summary>
public sealed record DeactivateAccountCommand(string? Reason) : IRequirePermission, IRequest<Unit>
{
    public string Permission => Permissions.AccountDeactivate;
}

public sealed class DeactivateAccountHandler(
    IIdentityStore store,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<DeactivateAccountCommand, Unit>
{
    public async Task<Unit> Handle(DeactivateAccountCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller ?? throw new UnAuthorizedException();
        var now = clock.UtcNow;

        var user = await store.FindUserByIdAsync(caller.UserId, cancellationToken)
            ?? throw new NotFoundException();

        user.Deactivate(now);
        await store.RevokeSessionsAsync(user.Id, Session.RevokedByDeactivation, now, cancellationToken);

        store.AddAudit(AuditLog.Record("AccountDeactivated", nameof(UserAccount), user.Id.ToString(), now, user.Id));
        await store.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
