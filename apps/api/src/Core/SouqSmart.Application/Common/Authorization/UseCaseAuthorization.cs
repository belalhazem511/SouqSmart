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

/// <summary>Any authenticated caller, without a capability check.</summary>
public interface IRequireAuthenticatedCaller
{
}
