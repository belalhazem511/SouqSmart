using System.Security.Cryptography;
using System.Text;

namespace SouqSmart.Domain.Security;

/// <summary>
/// Two-factor recovery codes. Ten codes of ten symbols from a 30-symbol alphabet
/// (no 0/O/1/I) give about 49 bits each; the value is stored only as a per-user hash.
/// </summary>
public static class RecoveryCodeGenerator
{
    public const int CodeCount = 10;
    public const int GroupLength = 5;

    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int Groups = 2;

    public static IReadOnlyList<string> CreateSet() =>
        Enumerable.Range(0, CodeCount).Select(_ => Create()).ToArray();

    public static string Create()
    {
        var groups = new string[Groups];

        for (var group = 0; group < Groups; group++)
        {
            var symbols = new char[GroupLength];

            for (var index = 0; index < GroupLength; index++)
            {
                symbols[index] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
            }

            groups[group] = new string(symbols);
        }

        return string.Join('-', groups);
    }

    /// <summary>Upper-cases and drops separators so `abcde-fghij` and `ABCDE FGHIJ` are the same code.</summary>
    public static string Normalize(string code) =>
        new(code.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    /// <summary>Hash bound to the user, so a hash copied from another row cannot be replayed.</summary>
    public static string Hash(Guid userId, string code) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{userId:N}:{Normalize(code)}")));
}
