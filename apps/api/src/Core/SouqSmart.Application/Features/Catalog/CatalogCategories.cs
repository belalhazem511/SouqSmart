using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Features.Catalog;

/// <summary>
/// The category tree rules shared by every catalog read (INV-08): a node is visible only when
/// it and every ancestor are active and not archived, so an archived parent hides its branch.
/// The tree is bounded (four levels), so it is resolved in memory once per request.
/// </summary>
public static class CatalogCategories
{
    public static IReadOnlyDictionary<Guid, Category> Visible(IReadOnlyList<Category> all)
    {
        var byId = all.ToDictionary(category => category.Id);
        var result = new Dictionary<Guid, Category>();

        foreach (var category in all)
        {
            if (IsVisible(category, byId, new HashSet<Guid>()))
            {
                result[category.Id] = category;
            }
        }

        return result;
    }

    public static bool IsVisible(Category category, IReadOnlyDictionary<Guid, Category> byId) =>
        IsVisible(category, byId, new HashSet<Guid>());

    /// <summary>The id plus every visible descendant — `categoryId` includes descendants (contract).</summary>
    public static IReadOnlyList<Guid> WithDescendants(
        IReadOnlyDictionary<Guid, Category> visible,
        Guid rootId)
    {
        if (!visible.ContainsKey(rootId))
        {
            return [];
        }

        var ids = new HashSet<Guid> { rootId };
        var pending = new Queue<Guid>([rootId]);

        while (pending.Count > 0)
        {
            var current = pending.Dequeue();

            foreach (var child in visible.Values.Where(category => category.ParentId == current))
            {
                if (ids.Add(child.Id))
                {
                    pending.Enqueue(child.Id);
                }
            }
        }

        return ids.ToArray();
    }

    /// <summary>Roots (or the requested parent's children) as a tree, cut at <paramref name="depth"/>.</summary>
    public static CategoryTreeDto[] Tree(
        IReadOnlyDictionary<Guid, Category> visible,
        Guid? parentId,
        int depth,
        IReadOnlyDictionary<Guid, int> productCounts)
    {
        if (depth <= 0)
        {
            return [];
        }

        return visible.Values
            .Where(category => category.ParentId == parentId)
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.NameEn, StringComparer.Ordinal)
            .Select(category => new CategoryTreeDto(
                category.Id,
                category.Slug,
                category.NameAr,
                category.NameEn,
                category.ParentId,
                IconUrl: null,
                productCounts.TryGetValue(category.Id, out var count) ? count : 0,
                Tree(visible, category.Id, depth - 1, productCounts)))
            .ToArray();
    }

    private static bool IsVisible(Category category, IReadOnlyDictionary<Guid, Category> byId, HashSet<Guid> seen)
    {
        if (!category.IsPubliclyVisible || !seen.Add(category.Id))
        {
            return false;
        }

        return category.ParentId is null
               || (byId.TryGetValue(category.ParentId.Value, out var parent)
                   && IsVisible(parent, byId, seen));
    }
}
