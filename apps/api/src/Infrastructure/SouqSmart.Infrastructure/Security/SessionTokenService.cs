using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Infrastructure.Security;

/// <summary>
/// 256-bit URL-safe session secrets and six-digit codes. Only hashes are stored:
/// a database leak cannot be replayed as a cookie.
/// </summary>
public sealed class SessionTokenService : ISessionTokenService
{
    private const int TokenBytes = 32;

    public string CreateSessionToken() =>
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));

    public string HashSessionToken(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public string CreateVerificationCode() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);

    public string HashVerificationCode(Guid userId, string code) =>
        Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes($"{userId:N}:{code}")));
}
