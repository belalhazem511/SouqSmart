namespace SouqSmart.Application.Common.Models;

/// <summary>
/// The catalog collections are cursor-paged (OD-20): the client keeps `nextCursor` and never
/// computes an offset. `nextCursor` is null on the last page.
/// </summary>
public sealed record CursorPage<T>(IReadOnlyList<T> Data, string? NextCursor, int Limit);
