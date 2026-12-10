using System.Text.Json;

namespace SouqSmart.Domain.Catalog;

/// <summary>
/// The canonical `jsonb` shape of `ProductVariant.Attributes` (OD-44): keys are attribute
/// `code`s in lowercase snake_case, values are always **strings** — an enum value's code, a
/// canonical decimal, or `"true"`/`"false"`. Native JSON numbers are refused, because then
/// `"100"` and `100` would both be legal and equality filters would break
/// (`02-catalog-filtering.md` §4).
/// </summary>
public static class VariantAttributes
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Produces the canonical JSON text (keys sorted), or `{}` for no attributes.</summary>
    public static string Canonicalize(IReadOnlyDictionary<string, string>? values)
    {
        var sorted = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (var (code, value) in values ?? new Dictionary<string, string>())
        {
            var key = code.Trim().ToLowerInvariant();

            if (key.Length == 0)
            {
                continue;
            }

            sorted[key] = value.Trim();
        }

        return JsonSerializer.Serialize(sorted, Options);
    }

    public static IReadOnlyDictionary<string, string> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, string>();
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json, Options)
                ?? new Dictionary<string, string>();
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>();
        }
    }

    public static string? ValueOf(string? json, string code) =>
        Parse(json).TryGetValue(code, out var value) ? value : null;

    public static string Empty { get; } = Canonicalize(null);
}
