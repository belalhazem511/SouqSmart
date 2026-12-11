namespace SouqSmart.Application.Common.Authorization;

/// <summary>
/// Declares the permission a use case needs. Marked requests are checked by
/// <see cref="Behaviors.AuthorizationBehavior{TRequest,TResponse}"/> before the handler runs.
/// </summary>
public interface IRequirePermission
{
    string Permission { get; }
}

/// <summary>Explicit opt-out for the handful of routes the contract defines as anonymous.</summary>
public interface IAnonymousRequest
{
}

/// <summary>
/// A use case that only an internal worker may run — never a browser request. It has no caller, so
/// the authorization behavior accepts it without one. The marker is a compile-time interface: no
/// header, body field or route can select it. No controller may accept or dispatch one, and
/// <c>InternalSystemRequestTests</c> enforces both rules.
/// </summary>
public interface IInternalSystemRequest
{
}

/// <summary>Any authenticated caller, without a capability check.</summary>
public interface IRequireAuthenticatedCaller
{
}
