namespace SouqSmart.Infrastructure.Persistence;

/// <summary>
/// Database functions owned by the `CatalogCore` migration. The methods are never executed in
/// C#: EF translates them to SQL, which keeps the numeric `attr.&lt;code&gt;` operators a real
/// numeric comparison instead of text comparison (`02-catalog-filtering.md` §3).
/// </summary>
public static class CatalogFunctions
{
    /// <summary>`catalog_attribute_numeric(jsonb, text) RETURNS numeric` — null when absent or not numeric.</summary>
    public static decimal? AttributeNumber(string attributes, string code) =>
        throw new InvalidOperationException("CatalogFunctions.AttributeNumber is translated to SQL only.");

    /// <summary>
    /// `catalog_attribute_text(jsonb, text) RETURNS text` — the raw string value, used by the
    /// `in` operator (a list of allowed values becomes one `IN (...)`).
    /// </summary>
    public static string? AttributeText(string attributes, string code) =>
        throw new InvalidOperationException("CatalogFunctions.AttributeText is translated to SQL only.");

    /// <summary>
    /// `catalog_category_visible(uuid) RETURNS boolean` — true only when the node and every
    /// ancestor are active and not archived (INV-08). Recursion lives in SQL so every read path
    /// (list, detail, counts) uses the same rule.
    /// </summary>
    public static bool CategoryVisible(Guid categoryId) =>
        throw new InvalidOperationException("CatalogFunctions.CategoryVisible is translated to SQL only.");

    /// <summary>
    /// `catalog_uuid_after(uuid, uuid) RETURNS boolean` — `left &gt; right` in the database's
    /// own uuid order. The keyset tiebreak must agree with `ORDER BY`, and .NET's ordering of a
    /// <see cref="Guid"/> is not PostgreSQL's, so the comparison is delegated to SQL.
    /// </summary>
    public static bool UuidAfter(Guid left, Guid right) =>
        throw new InvalidOperationException("CatalogFunctions.UuidAfter is translated to SQL only.");
}
