using System.Security.Cryptography;
using System.Text;

namespace SouqSmart.API.Security;

/// <summary>
/// Hashes the client address and user agent for audit rows. Raw addresses are not stored.
/// </summary>
public static class ClientFingerprint
{
    public static string? IpHash(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress?.ToString();

        return string.IsNullOrWhiteSpace(address)
            ? null
            : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(address)));
    }

    public static string? UserAgent(HttpContext context) =>
        context.Request.Headers.UserAgent.FirstOrDefault();
}
