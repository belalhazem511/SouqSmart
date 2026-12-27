using System.Security.Cryptography;
using System.Text;
using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Infrastructure.Security;

/// <summary>
/// RFC 6238 TOTP over a 30-second step with a ±1 step window, compatible with the
/// standard authenticator apps. No external package is needed.
/// </summary>
public sealed class TotpService : ITotpService
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int Digits = 6;
    private const int StepSeconds = 30;
    private const int Window = 1;

    public string GenerateSecret() =>
        Base32Encode(RandomNumberGenerator.GetBytes(20));

    public bool Verify(string base32Secret, string code, DateTimeOffset utcNow) =>
        TryVerify(base32Secret, code, utcNow, out _);

    public bool TryVerify(string base32Secret, string code, DateTimeOffset utcNow, out long matchedStep)
    {
        matchedStep = 0;

        if (string.IsNullOrWhiteSpace(base32Secret) || code.Length != Digits)
        {
            return false;
        }

        var secret = Base32Decode(base32Secret);

        if (secret.Length == 0)
        {
            return false;
        }

        var counter = utcNow.ToUnixTimeSeconds() / StepSeconds;

        for (var offset = -Window; offset <= Window; offset++)
        {
            var candidate = Compute(secret, counter + offset);

            if (CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(candidate),
                Encoding.ASCII.GetBytes(code)))
            {
                matchedStep = counter + offset;
                return true;
            }
        }

        return false;
    }

    private static string Compute(byte[] secret, long counter)
    {
        Span<byte> counterBytes = stackalloc byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counterBytes, counter);

        var hash = HMACSHA1.HashData(secret, counterBytes);
        var offset = hash[^1] & 0x0F;

        var binary = ((hash[offset] & 0x7F) << 24)
                     | (hash[offset + 1] << 16)
                     | (hash[offset + 2] << 8)
                     | hash[offset + 3];

        return (binary % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string Base32Encode(byte[] data)
    {
        var output = new StringBuilder((data.Length * 8 + 4) / 5);
        var buffer = 0;
        var bitsLeft = 0;

        foreach (var value in data)
        {
            buffer = (buffer << 8) | value;
            bitsLeft += 8;

            while (bitsLeft >= 5)
            {
                output.Append(Base32Alphabet[(buffer >> (bitsLeft - 5)) & 0x1F]);
                bitsLeft -= 5;
            }
        }

        if (bitsLeft > 0)
        {
            output.Append(Base32Alphabet[(buffer << (5 - bitsLeft)) & 0x1F]);
        }

        return output.ToString();
    }

    private static byte[] Base32Decode(string value)
    {
        var output = new List<byte>(value.Length * 5 / 8);
        var buffer = 0;
        var bitsLeft = 0;

        foreach (var character in value.TrimEnd('=').ToUpperInvariant())
        {
            var index = Base32Alphabet.IndexOf(character);

            if (index < 0)
            {
                return [];
            }

            buffer = (buffer << 5) | index;
            bitsLeft += 5;

            if (bitsLeft >= 8)
            {
                output.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                bitsLeft -= 8;
            }
        }

        return [.. output];
    }
}
