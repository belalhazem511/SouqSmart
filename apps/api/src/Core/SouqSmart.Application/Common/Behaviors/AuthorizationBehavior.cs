using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Exceptions;

namespace SouqSmart.Application.Common.Behaviors;

/// <summary>
/// Deny by default (ADR-09): a request that is neither anonymous nor bound to a permission
/// fails loudly instead of running unguarded.
/// </summary>
public sealed class AuthorizationBehavior<TRequest, TResponse>(ICallerContextAccessor callerAccessor)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is IAnonymousRequest)
        {
            return next();
        }

        // An internal worker request has no caller by design (the expiry sweep). Only a marked
        // request takes this path; no HTTP route can produce one.
        if (request is IInternalSystemRequest)
        {
            return next();
        }

        var caller = callerAccessor.Caller
            ?? throw new UnAuthorizedException();

        switch (request)
        {
            case IRequirePermission permission when !caller.Has(permission.Permission):
                throw new ForbiddenException();
            case IRequirePermission:
            case IRequireAuthenticatedCaller:
                return next();
            default:
                throw new InvalidOperationException(
                    $"{typeof(TRequest).Name} declares no authorization rule. " +
                    "Implement IRequirePermission, IRequireAuthenticatedCaller or IAnonymousRequest.");
        }
    }
}
