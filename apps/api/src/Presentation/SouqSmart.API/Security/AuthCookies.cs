using System.Buffers.Text;
using System.Security.Cryptography;

namespace SouqSmart.API.Security;

/// <summary>
/// Cookie names and the one place that writes or clears them (ADR-04).
/// The session cookie is httpOnly; the CSRF cookie is readable by the SPA on purpose,
/// because it is the value the SPA echoes in the `X-CSRF-TOKEN` header.
/// </summary>
public static class AuthCookies
{
    public const string Session = "ss_session";
    public const string Csrf = "ss_csrf";
    public const string CsrfHeader = "X-CSRF-TOKEN";

    /// <summary>The guest cart token: httpOnly, because it is the only proof of a guest cart.</summary>
    public const string GuestCart = "ss_cart";

    public static void WriteSession(HttpContext context, string token, DateTimeOffset expiresAt)
    {
        var secure = context.RequestServices
            .GetRequiredService<IConfiguration>()
            .GetSection("Auth").GetValue("CookieSecure", true);

        context.Response.Cookies.Append(Session, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = expiresAt,
            IsEssential = true,
        });

        WriteCsrf(context, secure);
    }

    public static void WriteCsrf(HttpContext context, bool secure)
    {
        if (!context.Request.Cookies.ContainsKey(Csrf))
        {
            context.Response.Cookies.Append(Csrf, NewCsrfToken(), new CookieOptions
            {
                HttpOnly = false,
                Secure = secure,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                IsEssential = true,
            });
        }
    }

    public static void Clear(HttpContext context)
    {
        var secure = context.RequestServices
            .GetRequiredService<IConfiguration>()
            .GetSection("Auth").GetValue("CookieSecure", true);

        context.Response.Cookies.Delete(Session, new CookieOptions { Secure = secure, Path = "/" });
        context.Response.Cookies.Delete(Csrf, new CookieOptions { Secure = secure, Path = "/" });
    }

    public static string NewCsrfToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(24));

    public static string NewGuestCartToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    /// <summary>Only the hash of this token is stored (INV-20); the raw value never leaves the cookie.</summary>
    public static void WriteGuestCart(HttpContext context, string token)
    {
        var secure = context.RequestServices
            .GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()
            .GetSection("Auth").GetValue("CookieSecure", true);

        context.Response.Cookies.Append(GuestCart, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = DateTimeOffset.UtcNow.AddDays(30),
            IsEssential = true,
        });
    }
}
