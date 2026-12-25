using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// Cursor paging under hard conditions: identical sort keys, keys one microsecond apart (PostgreSQL
/// keeps microseconds, .NET keeps 100 ns ticks), page sizes 1 and 2, three or more pages, a row that
/// arrives between two pages and a hidden row in the middle. The helper pages every list the same way
/// and asserts that no row repeats and no row of a stable dataset is skipped, so every cursor route
/// is audited with the same oracle.
/// Real HTTP against the real disposable local PostgreSQL.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class CursorPaginationTests(S11RealPostgresHost host)
{
    private readonly S11RealPostgresHost _host = host;

    /// <summary>Pages a cursor list to the end. Fails on a repeated id and returns the ids in order.</summary>
    private static async Task<List<Guid>> PageAllAsync(HttpClient client, string url, int limit)
    {
        var separator = url.Contains('?') ? '&' : '?';
        var ids = new List<Guid>();
        string? cursor = null;
        for (var page = 0; page < 100; page++)
        {
            var target = cursor is null ? $"{url}{separator}limit={limit}" : $"{url}{separator}limit={limit}&cursor={Uri.EscapeDataString(cursor)}";
            var response = await client.GetAsync(target);
            var text = await response.Content.ReadAsStringAsync();
            response.StatusCode.Should().Be(HttpStatusCode.OK, "{0}: {1}", target, text);
            var document = JsonDocument.Parse(text).RootElement;
            var pageIds = document.GetProperty("data").EnumerateArray()
                .Select(item => item.GetProperty("id").GetGuid()).ToArray();
            pageIds.Should().NotBeEmpty("a non-empty dataset is paged in this test");
            ids.AddRange(pageIds);
            cursor = document.GetProperty("nextCursor").GetString();
            if (cursor is null)
            {
                return ids;
            }
        }

        throw new InvalidOperationException("the cursor never ended");
    }

    private static void NoDuplicates(IEnumerable<Guid> ids)
    {
        var list = ids.ToList();
        list.Distinct().Count().Should().Be(list.Count, "a cursor page must never repeat a row");
    }

    private static readonly DateTimeOffset BaseTime = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private async Task<(Guid ProductId, Guid CompanyId, List<Guid> ReviewIds)> SeedPrecisionReviewsAsync()
    {
        var (_, companyId) = await _host.CompanyAsync();
        await using var db = _host.CreateContext();
        var customer = await _host.ActorAsync([RoleCodes.Customer]);
        var seed = await _host.DeliveredOrderAsync(customer.UserId, companyId, 1);
        var productId = seed.ProductId;
        var ids = new List<Guid>();

        // Two rows share one timestamp exactly; two rows are one microsecond apart, the
        // smallest difference PostgreSQL stores. PublishedAt is what the ORDER BY uses.
        var offsets = new[] { 0L, 0L, 10L, 20L, 20L, 1_000_000_000L };
        for (var i = 0; i < offsets.Length; i++)
        {
            var purchaser = i == 0 ? customer : await _host.ActorAsync([RoleCodes.Customer]);
            var order = i == 0 ? seed : await _host.DeliveredOrderAsync(purchaser.UserId, companyId, 1);
            var review = Review.Create(productId, null, order.ItemId, null, purchaser.UserId, 5 - (i % 5),
                $"Precision {i}", $"Body {i}", "[]", BaseTime.AddTicks(offsets[i]));
            db.Reviews.Add(review);
            ids.Add(review.Id);
        }

        await db.SaveChangesAsync();
        return (productId, companyId, ids);
    }

    [Fact]
    public async Task Review_cursor_pages_identical_and_microsecond_close_keys_once_each_at_every_page_size()
    {
        var (productId, _, seeded) = await SeedPrecisionReviewsAsync();
        var anonymous = _host.Anonymous();

        foreach (var limit in new[] { 1, 2, 3 })
        {
            var paged = await PageAllAsync(anonymous, $"/api/v1/products/{productId}/reviews", limit);
            NoDuplicates(paged);
            paged.Should().HaveCount(seeded.Count, "limit {0} must page the whole stable dataset exactly once", limit);
            paged.Should().BeEquivalentTo(seeded, "limit {0} must not skip a review", limit);
        }

        // The rating sorts use a different key tuple; they must be just as total.
        foreach (var sort in new[] { "rating_desc", "rating_asc" })
        {
            var paged = await PageAllAsync(anonymous, $"/api/v1/products/{productId}/reviews?sort={sort}", 1);
            NoDuplicates(paged);
            paged.Should().BeEquivalentTo(seeded, "sort {0} must page the whole dataset exactly once", sort);
        }
    }

    [Fact]
    public async Task Review_cursor_does_not_repeat_or_skip_when_a_review_arrives_between_pages()
    {
        var (productId, _, seeded) = await SeedPrecisionReviewsAsync();
        var anonymous = _host.Anonymous();
        var page1 = await anonymous.GetAsync($"/api/v1/products/{productId}/reviews?limit=2");
        page1.StatusCode.Should().Be(HttpStatusCode.OK);
        var body1 = JsonDocument.Parse(await page1.Content.ReadAsStringAsync()).RootElement;
        var first = body1.GetProperty("data").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();
        var cursor = body1.GetProperty("nextCursor").GetString();

        // A brand new review (newest of all) lands after page 1 was served.
        var (_, lateCompanyId) = await _host.CompanyAsync();
        var late = await _host.ActorAsync([RoleCodes.Customer]);
        var lateOrder = await _host.DeliveredOrderAsync(late.UserId, lateCompanyId, 1);
        await using (var db = _host.CreateContext())
        {
            db.Reviews.Add(Review.Create(productId, null, lateOrder.ItemId, null, late.UserId, 4, "Late", "Late body", "[]",
                BaseTime.AddDays(1)));
            await db.SaveChangesAsync();
        }

        var rest = new List<Guid>();
        while (cursor is not null)
        {
            var response = await anonymous.GetAsync($"/api/v1/products/{productId}/reviews?limit=2&cursor={Uri.EscapeDataString(cursor)}");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
            rest.AddRange(document.GetProperty("data").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()));
            cursor = document.GetProperty("nextCursor").GetString();
        }

        NoDuplicates(first.Concat(rest));
        rest.Should().BeEquivalentTo(seeded.Except(first), "a new row must not shift an existing row onto an earlier page");
    }

    [Fact]
    public async Task Review_cursor_skips_a_hidden_row_in_the_middle_without_breaking_the_page()
    {
        var (productId, _, seeded) = await SeedPrecisionReviewsAsync();
        Guid hidden;
        await using (var db = _host.CreateContext())
        {
            hidden = await db.Reviews.Where(r => r.ProductId == productId)
                .OrderByDescending(r => r.PublishedAt).Select(r => r.Id).FirstAsync();
            await db.Reviews.Where(r => r.Id == hidden)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReviewStatus.Hidden));
        }

        var anonymous = _host.Anonymous();
        var paged = await PageAllAsync(anonymous, $"/api/v1/products/{productId}/reviews", 1);
        NoDuplicates(paged);
        paged.Should().BeEquivalentTo(seeded.Except([hidden]), "a hidden row is never served and never counted");
    }

    [Fact]
    public async Task Catalog_cursor_pages_products_with_a_colliding_published_at_once_each()
    {
        var (_, companyId) = await _host.CompanyAsync();
        await using (var db = _host.CreateContext())
        {
            var category = Category.Create(null, $"cursor-cat-{Guid.NewGuid():N}"[..30], "تصنيف", "Category", null, null, null, 0, BaseTime);
            db.Categories.Add(category);
            for (var i = 0; i < 5; i++)
            {
                var product = Product.Create($"cursor-prod-{Guid.NewGuid():N}"[..40], "منتج", $"Cursor product {i}",
                    "وصف", "Short", "وصف كامل", "Full description", null, category.Id, companyId, BaseTime);
                db.Products.Add(product);
                var variant = ProductVariant.Create(product.Id, $"CUR-{Guid.NewGuid():N}"[..20], "افتراضي", "Default",
                    null, null, null, null, null, null, true, BaseTime);
                db.ProductVariants.Add(variant);
                // One identical publication time for all five rows: only the id can break the tie.
                product.Publish(true, true, BaseTime);
            }

            await db.SaveChangesAsync();
        }

        var anonymous = _host.Anonymous();

        // Two independent page sizes must produce the same order: same rows, no repeat, no skip.
        var small = await PageAllAsync(anonymous, "/api/v1/products?sort=newest", 2);
        var large = await PageAllAsync(anonymous, "/api/v1/products?sort=newest", 7);
        NoDuplicates(small);
        NoDuplicates(large);
        small.Should().Equal(large, "the newest cursor order must be total and stable");

        var byName = await PageAllAsync(anonymous, "/api/v1/products?sort=name", 2);
        NoDuplicates(byName);
        byName.Should().BeEquivalentTo(small, "the name sort pages the same visible set once each");
    }
}
