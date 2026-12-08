namespace SouqSmart.Application.Common.Abstractions;

/// <summary>
/// Issues opaque session secrets and one-time codes. Only hashes are persisted.
/// </summary>
public interface ISessionTokenService
{
    /// <summary>URL-safe session secret. Returned to the client once, in a cookie.</summary>
    string CreateSessionToken();

    /// <summary>SHA-256 of the session secret, hex-lower. This is what the database holds.</summary>
    string HashSessionToken(string token);

    /// <summary>Six-digit numeric code for email verification and password reset.</summary>
    string CreateVerificationCode();

    /// <summary>Hash of a code, bound to its user so a hash from one row cannot be replayed on another.</summary>
    string HashVerificationCode(Guid userId, string code);
}
