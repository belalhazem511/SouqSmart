namespace SouqSmart.Application.Common.Abstractions;

/// <summary>
/// The authenticated caller, resolved by the transport (session cookie) on every request.
/// Roles and permissions here were read from the database, never from the request body,
/// a header or a client token (INV-06).
/// </summary>
public sealed record CallerContext(
    Guid UserId,
    Guid SessionId,
    string ActiveRole,
    IReadOnlyCollection<string> Roles,
    IReadOnlyCollection<string> Permissions)
{
    public bool Has(string permission) =>
        Permissions.Contains(permission, StringComparer.Ordinal);

    public bool IsInRole(string role) =>
        Roles.Contains(role, StringComparer.OrdinalIgnoreCase);
}

public interface ICallerContextAccessor
{
    CallerContext? Caller { get; }
}
