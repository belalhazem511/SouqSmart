namespace SouqSmart.Application.Common.Abstractions;

/// <summary>TOTP (RFC 6238) verification for admin second factors (INV-05).</summary>
public interface ITotpService
{
    string GenerateSecret();

    /// <summary>Accepts the current 30-second step and one step of drift in each direction.</summary>
    bool Verify(string base32Secret, string code, DateTimeOffset utcNow);
}
