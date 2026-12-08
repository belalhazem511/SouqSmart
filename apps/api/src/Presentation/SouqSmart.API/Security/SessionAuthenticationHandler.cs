using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Security;

namespace SouqSmart.API.Security;

/// <summary>
/// Resolves the served session cookie to an identity on **every** request (ADR-04).
/// Roles and permissions are read from the database, so a revoked session, a suspended
/// account or a removed role fails on the next request (INV-06, RACE-18). No cache means
/// revocation is immediate rather than "within 30 seconds".
/// </summary>
public sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IIdentityStore store,
    ISessionTokenService tokens,
    HttpCallerContextAccessor callerAccessor) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Session";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(AuthCookies.Session, out var token) || string.IsNullOrWhiteSpace(token))
        {
            return AuthenticateResult.NoResult();
        }

        var now = DateTimeOffset.UtcNow;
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
        string[] permissions = setupOnly ? [] : Permissions.ForRoles(roles).ToArray();

        callerAccessor.Caller = new CallerContext(session.UserId, session.Id, activeRole, roles, permissions);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, session.UserId.ToString()),
            new("sid", session.Id.ToString()),
            new(ClaimTypes.Role, activeRole),
        };

        claims.AddRange(permissions.Select(permission => new Claim("perm", permission)));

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
