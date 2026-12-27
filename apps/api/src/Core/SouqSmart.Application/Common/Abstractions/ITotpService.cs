namespace SouqSmart.Application.Common.Abstractions;

/// <summary>TOTP (RFC 6238) verification for admin second factors (INV-05).</summary>
public interface ITotpService
{
    string GenerateSecret();

    /// <summary>Accepts the current 30-second step and one step of drift in each direction.</summary>
    bool Verify(string base32Secret, string code, DateTimeOffset utcNow);

    /// <summary>
    /// Same window as <see cref="Verify"/>, and also reports the step the accepted code belongs to.
    /// The replay guard stores that step, never the clock step: a code used just before a 30-second
    /// boundary is still inside the ±1 window after it, and must stay refused (S11 part 5).
    /// </summary>
    bool TryVerify(string base32Secret, string code, DateTimeOffset utcNow, out long matchedStep);
}
