using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Exceptions;

namespace SouqSmart.Application.Features.Authentication;

public sealed record LogoutCommand(bool AllDevices) : IRequireAuthenticatedCaller, IRequest<Unit>;

public sealed class LogoutHandler(
    IIdentityStore store,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<LogoutCommand, Unit>
{
    public async Task<Unit> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller ?? throw new UnAuthorizedException();
        var now = clock.UtcNow;

        if (request.AllDevices)
        {
            await store.RevokeSessionsAsync(caller.UserId, Session.RevokedByUser, now, cancellationToken);
        }
        else
        {
            var session = await store.FindSessionByIdAsync(caller.SessionId, cancellationToken);

            if (session is not null && session.UserId == caller.UserId)
            {
                session.Revoke(now, Session.RevokedByLogout);
            }
        }

        store.AddAudit(AuditLog.Record(
            request.AllDevices ? "LoggedOutAllDevices" : "LoggedOut",
            nameof(Session),
            caller.SessionId.ToString(),
            now,
            caller.UserId));

        await store.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
