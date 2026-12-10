using System.Globalization;
using System.Text;

namespace SouqSmart.Domain.Catalog;

/// <summary>
/// Normalization for catalog search and for the stored search column (ADR-12, OD-28):
/// lowercase, Arabic alef/hamza/taa-marbuta unified, diacritics and tatweel removed,
/// Latin diacritics dropped, whitespace collapsed. Both languages go through the same
/// function, so one `q` matches Arabic and English names.
/// </summary>
public static class SearchText
{
    /// <summary>Shortest query that is worth running; shorter input is a validation error.</summary>
    public const int MinimumQueryLength = 2;

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var lastWasSpace = false;

        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var mapped = character switch
            {
                '\u0622' or '\u0623' or '\u0625' => '\u0627', // alef with madda / hamza above / below
                '\u0629' => '\u0647',                          // taa marbuta → haa
                '\u0649' => '\u064a',                          // alef maksura → yaa
                '\u0640' => '\0',                              // tatweel
                _ => character,
            };

            if (mapped == '\0')
            {
                continue;
            }

            if (char.IsWhiteSpace(mapped))
            {
                if (!lastWasSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                    lastWasSpace = true;
                }

                continue;
            }

            builder.Append(mapped);
            lastWasSpace = false;
        }

        return builder.ToString().TrimEnd();
    }

    /// <summary>The stored search column: normalized Arabic name and English name together.</summary>
    public static string For(string nameAr, string nameEn)
    {
        var ar = Normalize(nameAr);
        var en = Normalize(nameEn);

        return ar.Length == 0 ? en : en.Length == 0 ? ar : $"{ar} {en}";
    }
}
