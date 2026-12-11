namespace SouqSmart.Application.Common.Abstractions;

/// <summary>
/// Reversible protection for secrets that must be read back (the TOTP secret).
/// Passwords are never stored with this: they are hashed.
/// </summary>
public interface ISecretProtector
{
    string Protect(string plaintext);

    string Unprotect(string protectedValue);
}
