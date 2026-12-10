using Microsoft.AspNetCore.Mvc;

namespace SouqSmart.API.Controllers;

/// <summary>
/// The raw query dictionary the catalog handlers need: `attr.&lt;code&gt;` keys cannot be model
/// bound one by one, and splitting them here would put filter parsing in two places.
/// </summary>
internal static class TrackedQuery
{
    public static IReadOnlyDictionary<string, string[]> Parameters(HttpRequest request) =>
        request.Query.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Select(value => value ?? string.Empty).ToArray(),
            StringComparer.OrdinalIgnoreCase);
}
