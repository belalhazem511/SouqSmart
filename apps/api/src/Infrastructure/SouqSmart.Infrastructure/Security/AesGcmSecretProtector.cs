using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Infrastructure.Security;

/// <summary>
/// AES-256-GCM protection for secrets that must be read back (the TOTP secret).
/// The key comes from `Auth:SecretEncryptionKey` (base64, 32 bytes) and is never logged.
/// A missing or short key fails at construction: no silent weak default is used.
/// </summary>
public sealed class AesGcmSecretProtector : ISecretProtector
{
    private const int NonceBytes = 12;
    private const int TagBytes = 16;
    private const int KeyBytes = 32;
    private const string Prefix = "v1";

    private readonly byte[] _key;

    public AesGcmSecretProtector(IConfiguration configuration)
    {
        var configured = configuration["Auth:SecretEncryptionKey"];

        if (string.IsNullOrWhiteSpace(configured))
        {
            throw new InvalidOperationException(
                "Auth:SecretEncryptionKey is required. Set it to a base64 value of 32 bytes to protect second-factor secrets.");
        }

        byte[] key;

        try
        {
            key = Convert.FromBase64String(configured);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Auth:SecretEncryptionKey must be base64.");
        }

        if (key.Length != KeyBytes)
        {
            throw new InvalidOperationException("Auth:SecretEncryptionKey must decode to 32 bytes.");
        }

        _key = key;
    }

    public string Protect(string plaintext)
    {
        var nonce = RandomNumberGenerator.GetBytes(NonceBytes);
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagBytes];

        using var aes = new AesGcm(_key, TagBytes);
        aes.Encrypt(nonce, plain, cipher, tag);

        return string.Join('.', Prefix, Convert.ToBase64String(nonce), Convert.ToBase64String(tag), Convert.ToBase64String(cipher));
    }

    public string Unprotect(string protectedValue)
    {
        var parts = protectedValue.Split('.');

        if (parts.Length != 4 || parts[0] != Prefix)
        {
            throw new CryptographicException("The protected value is not in the expected format.");
        }

        var nonce = Convert.FromBase64String(parts[1]);
        var tag = Convert.FromBase64String(parts[2]);
        var cipher = Convert.FromBase64String(parts[3]);
        var plain = new byte[cipher.Length];

        using var aes = new AesGcm(_key, TagBytes);
        aes.Decrypt(nonce, cipher, tag, plain);

        return Encoding.UTF8.GetString(plain);
    }
}
