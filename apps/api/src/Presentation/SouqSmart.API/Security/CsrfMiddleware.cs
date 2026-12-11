using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Localization;

namespace SouqSmart.API.Security;

/// <summary>
/// Double-submit CSRF protection with an Origin/Referer check (ADR-04).
/// <para>
/// Scope: unsafe methods on a request that carries a session cookie. Anonymous calls
/// (register, login, verify, forgot) carry no session, so there is no privileged action
/// to forge.
/// </para>
/// </summary>
public sealed class CsrfMiddleware(RequestDelegate next, IConfiguration configuration)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly HashSet<string> SafeMethods =
        new(StringComparer.OrdinalIgnoreCase) { "GET", "HEAD", "OPTIONS", "TRACE" };

    public async Task InvokeAsync(HttpContext context)
    {
        if (SafeMethods.Contains(context.Request.Method))
        {
            if (context.Request.Cookies.ContainsKey(AuthCookies.Session))
            {
                AuthCookies.WriteCsrf(context, IsCookieSecure);
            }

            await next(context);
            return;
        }

        if (context.Request.Cookies.ContainsKey(AuthCookies.Session) && !IsTrusted(context))
        {
            await WriteRejectionAsync(context);
            return;
        }

        await next(context);
    }

    private bool IsCookieSecure => configuration.GetSection("Auth").GetValue("CookieSecure", true);

    private bool IsTrusted(HttpContext context) =>
        HasValidToken(context) && IsOriginAllowed(context);

    private static bool HasValidToken(HttpContext context)
    {
        var header = context.Request.Headers[AuthCookies.CsrfHeader].FirstOrDefault();
        var cookie = context.Request.Cookies[AuthCookies.Csrf];

        if (string.IsNullOrEmpty(header) || string.IsNullOrEmpty(cookie) || header.Length < 16)
        {
            return false;
        }

        var headerBytes = Encoding.UTF8.GetBytes(header);
        var cookieBytes = Encoding.UTF8.GetBytes(cookie);

        return headerBytes.Length == cookieBytes.Length
               && CryptographicOperations.FixedTimeEquals(headerBytes, cookieBytes);
    }

    private bool IsOriginAllowed(HttpContext context)
    {
        var allowed = configuration.GetSection("Web:AllowedOrigins").Get<string[]>() ?? [];

        if (context.Request.Headers.Origin.FirstOrDefault() is { Length: > 0 } origin)
        {
            return allowed.Length == 0
                ? false
                : allowed.Contains(origin, StringComparer.OrdinalIgnoreCase);
        }

        if (context.Request.Headers.Referer.FirstOrDefault() is { Length: > 0 } referer)
        {
            if (!Uri.TryCreate(referer, UriKind.Absolute, out var refererUri))
            {
                return false;
            }

            return allowed.Any(candidate =>
                Uri.TryCreate(candidate, UriKind.Absolute, out var allowedUri)
                && string.Equals(allowedUri.Authority, refererUri.Authority, StringComparison.OrdinalIgnoreCase));
        }

        // No Origin and no Referer: a non-browser client that already holds the httpOnly
        // cookie. A browser always sends Origin on a cross-site unsafe request.
        return true;
    }

    private static async Task WriteRejectionAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json; charset=utf-8";

        var locale = ErrorMessages.ResolveLocale(
            context.Request.Headers.AcceptLanguage.FirstOrDefault()
            ?? context.Request.Headers["x-locale"].FirstOrDefault());

        await context.Response.WriteAsync(JsonSerializer.Serialize(
            new ErrorResponse
            {
                StatusCode = StatusCodes.Status403Forbidden,
                Code = ErrorCodes.CsrfFailed,
                ErrorMessage = ErrorMessages.Get(ErrorCodes.CsrfFailed, locale),
            },
            JsonOptions));
    }
}
