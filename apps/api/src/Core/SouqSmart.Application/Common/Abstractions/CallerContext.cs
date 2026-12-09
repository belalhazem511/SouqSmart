using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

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
    IReadOnlyCollection<string> Permissions,
    Guid? ActiveCompanyId = null,
    CompanyMembershipRole? CompanyRole = null)
{
    public bool Has(string permission) =>
        Permissions.Contains(permission, StringComparer.Ordinal);

    public bool IsInRole(string role) =>
        Roles.Contains(role, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The company a vendor handler must act for. It exists only when the transport validated
    /// an active membership, so a handler never reads a company id from the request (INV-03).
    /// </summary>
    public Guid RequireActiveCompanyId() =>
        ActiveCompanyId ?? throw new ForbiddenException();
}

public interface ICallerContextAccessor
{
    CallerContext? Caller { get; }
}
