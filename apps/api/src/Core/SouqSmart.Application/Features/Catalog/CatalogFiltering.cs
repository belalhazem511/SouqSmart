using Attribute = SouqSmart.Domain.Entities.Attribute;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Catalog;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Catalog;

/// <summary>
/// The query surface of `02-catalog-filtering.md`: sort names, `attr.&lt;code&gt;` parsing with the
/// operator syntax, the attribute-filter semantics (one variant must satisfy every predicate),
/// and the opaque cursor used by every catalog collection.
/// </summary>
public static class CatalogFiltering
{
    /// <summary>A performance contract, not a UI limit (filtering doc §2 rule 6).</summary>
    public const int MaximumAttributeFilters = 8;

    public const int MaximumLimit = 48;

    public const int DefaultLimit = 24;

    /// <summary>
    /// `price_asc`/`price_desc` sort on the cheapest active offer, then on the id, so two products
    /// with the same price never swap between pages. A product with no offer sorts last. An
    /// unsupported sort is `400 INVALID_SORT`, never a silent id order.
    /// </summary>
    public static readonly IReadOnlyList<string> Sorts =
        ["relevance", "newest", "rating", "name", "price_asc", "price_desc"];

    public static bool IsPriceSort(string sort) =>
        sort is "price_asc" or "price_desc";

    /// <summary>Default is `relevance` with a text query, otherwise `newest`.</summary>
    public static string NormalizeSort(string? sort, bool hasText)
    {
        var value = string.IsNullOrWhiteSpace(sort)
            ? hasText ? "relevance" : "newest"
            : sort.Trim().ToLowerInvariant();

        if (!Sorts.Contains(value, StringComparer.Ordinal))
        {
            throw new BusinessRuleException(ErrorCodes.InvalidSort);
        }

        return value;
    }

    /// <summary>
    /// Parses every `attr.&lt;code&gt;` parameter. An unknown or non-filterable code, a bad operator,
    /// or a non-numeric value on a numeric attribute is `400 INVALID_FILTER` — never ignored.
    /// </summary>
    public static IReadOnlyList<AttributePredicate> ParseAttributes(
        IReadOnlyDictionary<string, string[]> parameters,
        IReadOnlyList<Attribute> filterable)
    {
        var byCode = filterable.ToDictionary(attribute => attribute.Code, StringComparer.OrdinalIgnoreCase);
        var predicates = new List<AttributePredicate>();
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, rawValues) in parameters)
        {
            if (!key.StartsWith("attr.", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var code = key["attr.".Length..].Trim().ToLowerInvariant();

            if (!byCode.TryGetValue(code, out var attribute))
            {
                throw new BusinessRuleException(ErrorCodes.InvalidFilter);
            }

            codes.Add(code);

            if (codes.Count > MaximumAttributeFilters)
            {
                throw new BusinessRuleException(ErrorCodes.InvalidFilter);
            }

            foreach (var rawValue in rawValues)
            {
                foreach (var piece in rawValue.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var (operation, operands) = SplitOperator(piece);
                    ValidateOperands(attribute, operation, operands, code);

                    predicates.Add(new AttributePredicate(code, operation, operands));
                }
            }
        }

        return predicates;
    }

    /// <summary>
    /// True when one variant satisfies **all** predicates. A product matches through a single
    /// variant, never through different variants satisfying different predicates (§3).
    /// </summary>
    public static bool MatchesVariant(string attributesJson, IReadOnlyList<AttributePredicate> predicates)
    {
        if (predicates.Count == 0)
        {
            return true;
        }

        var values = VariantAttributes.Parse(attributesJson);

        return predicates.All(predicate => Matches(values, predicate));
    }

    private static bool Matches(IReadOnlyDictionary<string, string> values, AttributePredicate predicate)
    {
        values.TryGetValue(predicate.Code, out var actual);

        return predicate.Operator switch
        {
            AttributeOperator.Equal => actual is not null
                && predicate.Values.Contains(actual, StringComparer.OrdinalIgnoreCase),
            // The SQL shape is NOT containment, so a variant that omits the attribute passes.
            AttributeOperator.NotEqual => actual is null
                || !predicate.Values.Contains(actual, StringComparer.OrdinalIgnoreCase),
            AttributeOperator.In => actual is not null
                && predicate.Values.Contains(actual, StringComparer.OrdinalIgnoreCase),
            AttributeOperator.GreaterOrEqual => Compare(actual, predicate.Values[0]) >= 0,
            AttributeOperator.LessOrEqual => Compare(actual, predicate.Values[0]) <= 0,
            AttributeOperator.GreaterThan => Compare(actual, predicate.Values[0]) > 0,
            AttributeOperator.LessThan => Compare(actual, predicate.Values[0]) < 0,
            AttributeOperator.IsTrue => string.Equals(actual, "true", StringComparison.OrdinalIgnoreCase),
            AttributeOperator.IsFalse => string.Equals(actual, "false", StringComparison.OrdinalIgnoreCase),
            _ => false,
        };
    }

    private static int Compare(string? actual, string expected)
    {
        if (actual is null
            || !decimal.TryParse(actual, NumberStyles.Number, CultureInfo.InvariantCulture, out var left)
            || !decimal.TryParse(expected, NumberStyles.Number, CultureInfo.InvariantCulture, out var right))
        {
            return int.MinValue;
        }

        return left.CompareTo(right);
    }

    private static (AttributeOperator Operator, IReadOnlyList<string> Operands) SplitOperator(string piece)
    {
        var separator = piece.IndexOf(':');

        if (separator <= 0)
        {
            return (AttributeOperator.Equal, [piece.Trim()]);
        }

        var prefix = piece[..separator].Trim().ToLowerInvariant();
        var rest = piece[(separator + 1)..].Trim();

        return prefix switch
        {
            "eq" => (AttributeOperator.Equal, [rest]),
            "neq" => (AttributeOperator.NotEqual, [rest]),
            "in" => (AttributeOperator.In, rest.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)),
            "gte" => (AttributeOperator.GreaterOrEqual, [rest]),
            "lte" => (AttributeOperator.LessOrEqual, [rest]),
            "gt" => (AttributeOperator.GreaterThan, [rest]),
            "lt" => (AttributeOperator.LessThan, [rest]),
            "true" when rest.Length == 0 => (AttributeOperator.IsTrue, ["true"]),
            "false" when rest.Length == 0 => (AttributeOperator.IsFalse, ["false"]),
            // An unknown prefix is part of the value, not an operator (a literal value may contain ':').
            _ => (AttributeOperator.Equal, [piece.Trim()]),
        };
    }

    private static void ValidateOperands(
        Attribute attribute,
        AttributeOperator operation,
        IReadOnlyList<string> operands,
        string code)
    {
        if (operands.Count == 0 || operands.Any(string.IsNullOrWhiteSpace))
        {
            throw new BusinessRuleException(ErrorCodes.InvalidFilter);
        }

        if (operation is AttributeOperator.GreaterOrEqual or AttributeOperator.LessOrEqual
            or AttributeOperator.GreaterThan or AttributeOperator.LessThan)
        {
            if (attribute.DataType != AttributeDataType.Number
                || operands.Any(value => !decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _)))
            {
                throw new BusinessRuleException(ErrorCodes.InvalidFilter);
            }
        }

        if (operation is AttributeOperator.IsTrue or AttributeOperator.IsFalse
            && attribute.DataType != AttributeDataType.Boolean)
        {
            throw new BusinessRuleException(ErrorCodes.InvalidFilter);
        }
    }

    /// <summary>A short, stable hash of the filter+sort surface, so a cursor cannot be replayed elsewhere.</summary>
    public static string FilterHash(string canonical)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));

        return Convert.ToHexString(bytes)[..16].ToLowerInvariant();
    }

    public static string EncodeCursor(string sort, string sortKey, Guid id, string filterHash)
    {
        var payload = JsonSerializer.Serialize(new CursorPayload(1, sort, sortKey, id.ToString("N"), filterHash));

        return Base64UrlEncode(Encoding.UTF8.GetBytes(payload));
    }

    /// <summary>A cursor from another sort, another filter set, or a tampered value is `400 INVALID_CURSOR`.</summary>
    public static CatalogCursorPosition DecodeCursor(string cursor, string sort, string filterHash)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<CursorPayload>(
                Encoding.UTF8.GetString(Base64UrlDecode(cursor)));

            if (payload is null
                || payload.V != 1
                || !string.Equals(payload.S, sort, StringComparison.Ordinal)
                || !string.Equals(payload.H, filterHash, StringComparison.Ordinal)
                || !Guid.TryParseExact(payload.Id, "N", out var id))
            {
                throw new BusinessRuleException(ErrorCodes.InvalidCursor);
            }

            return new CatalogCursorPosition(sort, payload.K, id);
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            throw new BusinessRuleException(ErrorCodes.InvalidCursor);
        }
    }

    /// <summary>JSON, not a delimited string: a sort key may contain any character (`|`, `:`, a name).</summary>
    private sealed record CursorPayload(int V, string S, string K, string Id, string H);

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded += (padded.Length % 4) switch { 2 => "==", 3 => "=", _ => string.Empty };

        return Convert.FromBase64String(padded);
    }
}

