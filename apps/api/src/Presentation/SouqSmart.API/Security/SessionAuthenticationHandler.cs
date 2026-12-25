using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;

namespace SouqSmart.API.Security;

/// <summary>
/// Resolves the served session cookie to an identity on **every** request (ADR-04).
/// Roles and permissions are read from the database, so a revoked session, a suspended
/// account or a removed role fails on the next request (INV-06, RACE-18). No cache means
/// revocation is immediate rather than "within 30 seconds".
/// <para>
/// A vendor-mode session also carries a company context (A-6). The membership behind it is
/// re-read here, so a removed member, a suspended company or an archived company stops the
/// session on the next request instead of leaving a stale company id in play.
/// </para>
/// </summary>
public sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IIdentityStore store,
    ICompanyStore companies,
    ISessionTokenService tokens,
    IClock clock,
    HttpCallerContextAccessor callerAccessor) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Session";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(AuthCookies.Session, out var token) || string.IsNullOrWhiteSpace(token))
        {
            return AuthenticateResult.NoResult();
        }

        // The injected clock, not the wall clock: session lifetime is testable and a paused runner cannot move it.
        var now = clock.UtcNow;
        var session = await store.FindSessionByTokenHashAsync(tokens.HashSessionToken(token), Context.RequestAborted);

        if (session is null || !session.IsActive(now))
        {
            return AuthenticateResult.NoResult();
        }

        var user = await store.FindUserByIdAsync(session.UserId, Context.RequestAborted);

        if (user is null || !user.IsActive)
        {
            return AuthenticateResult.NoResult();
        }

        // A setup-only session (privileged account without a second factor) carries no roles
        // and no permissions, so it can reach the two enrolment routes and nothing else.
        var setupOnly = string.Equals(session.ActiveRole, Domain.Entities.Session.TwoFactorSetupRole, StringComparison.Ordinal);

        string[] roles = setupOnly
            ? []
            : (await store.GetRoleCodesAsync(session.UserId, Context.RequestAborted)).ToArray();

        if (roles.Length == 0 && !setupOnly)
        {
            // A user without a role has no authority at all.
            return AuthenticateResult.NoResult();
        }

        var activeRole = setupOnly ? Domain.Entities.Session.TwoFactorSetupRole : ResolveActiveRole(session.ActiveRole, roles);

        // Vendor mode needs a live company context. If it is gone, the session cannot act as a
        // vendor any more, so it stops authenticating and the client must switch again.
        CompanyMembershipRole? companyRole = null;

        if (!setupOnly && string.Equals(activeRole, RoleCodes.Vendor, StringComparison.Ordinal))
        {
            var membership = session.ActiveCompanyId is null
                ? null
                : await companies.FindActiveMembershipAsync(session.UserId, session.ActiveCompanyId.Value, Context.RequestAborted);

            var company = membership is null
                ? null
                : await companies.FindByIdAsync(membership.CompanyId, Context.RequestAborted);

            if (membership is null || company is null || company.Status == CompanyStatus.Archived)
            {
                return AuthenticateResult.NoResult();
            }

            companyRole = membership.Role;
        }

        var permissions = setupOnly ? [] : Permissions.ForRoles(roles).ToList();

        if (companyRole is not null)
        {
            permissions.AddRange(Permissions.ForCompanyContext());
        }

        callerAccessor.Caller = new CallerContext(
            session.UserId,
            session.Id,
            activeRole,
            roles,
            permissions.Distinct(StringComparer.Ordinal).OrderBy(permission => permission, StringComparer.Ordinal).ToArray(),
            companyRole is null ? null : session.ActiveCompanyId,
            companyRole);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, session.UserId.ToString()),
            new("sid", session.Id.ToString()),
            new(ClaimTypes.Role, activeRole),
        };

        if (session.ActiveCompanyId is not null && companyRole is not null)
        {
            claims.Add(new Claim("cid", session.ActiveCompanyId.Value.ToString()));
        }

        claims.AddRange(permissions.Distinct(StringComparer.Ordinal).Select(permission => new Claim("perm", permission)));

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);

        return AuthenticateResult.Success(
            new AuthenticationTicket(principal, new AuthenticationProperties { ExpiresUtc = session.ExpiresAt }, SchemeName));
    }

    private static string ResolveActiveRole(string requestedRole, IReadOnlyCollection<string> roles)
    {
        if (string.Equals(requestedRole, RoleCodes.Vendor, StringComparison.OrdinalIgnoreCase)
            && roles.Contains(RoleCodes.Vendor))
        {
            return RoleCodes.Vendor;
        }

        if (roles.Any(RoleCodes.Privileged.Contains))
        {
            return roles.First(RoleCodes.Privileged.Contains);
        }

        return RoleCodes.Customer;
    }
}
