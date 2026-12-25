using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// Public review lists to the contract: an opaque cursor page with a stable tie-break plus a
/// `summary` computed from Published rows only, anonymous access. Also proves that the refund
/// estimate recorded at return creation is a snapshot estimate only.
/// Real HTTP against the real disposable local PostgreSQL; no store is replaced.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class S11ReviewListTests(S11RealPostgresHost host)
{
    private readonly S11RealPostgresHost _host = host;

    private sealed record Purchaser(Guid UserId, Guid ItemId, Guid OrderId, string OrderNumber, Guid ProductId);

    private async Task<Purchaser> PurchaserAsync(Guid companyId)
    {
        var customer = await _host.ActorAsync([RoleCodes.Customer]);
        var seed = await _host.DeliveredOrderAsync(customer.UserId, companyId, 1);
        await using var db = _host.CreateContext();
        var number = await db.Orders.AsNoTracking().Where(o => o.Id == seed.OrderId).Select(o => o.OrderNumber).SingleAsync();
        return new Purchaser(customer.UserId, seed.ItemId, seed.OrderId, number, seed.ProductId);
    }

    private async Task<Review> SeedReviewAsync(
        Guid productId, Guid? companyId, Purchaser purchaser, int rating, DateTimeOffset publishedAt,
        string? title = null, string? body = null, string media = "[]")
    {
        await using var db = _host.CreateContext();
        var review = Review.Create(productId, null, purchaser.ItemId, companyId, purchaser.UserId, rating,
            title ?? $"Title {rating}", body ?? $"Body {rating}", media, publishedAt);
        db.Reviews.Add(review);
        await db.SaveChangesAsync();
        return review;
    }

    private static async Task<JsonElement> OkAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, "{0}: {1}", url, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task ExpectErrorAsync(HttpClient client, string url, HttpStatusCode status, string code)
    {
        var response = await client.GetAsync(url);
        response.StatusCode.Should().Be(status, url);
        (await S11Http.CodeOf(response)).Should().Be(code, url);
    }

    private static Guid IdOf(JsonElement element) => element.GetProperty("id").GetGuid();

    private static Guid[] IdsOf(JsonElement page) =>
        page.GetProperty("data").EnumerateArray().Select(IdOf).ToArray();

    [Fact]
    public async Task Product_review_list_is_cursor_paged_with_summary_recomputed_from_published_rows()
    {
        var (_, companyId) = await _host.CompanyAsync();
        var first = await PurchaserAsync(companyId);
        var productId = first.ProductId;
        var baseTime = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var ratings = new[] { 5, 4, 4, 2, 1 };
        var seeded = new List<(Guid Id, int Rating, DateTimeOffset At, string Title, string Body, Guid UserId)>();

        for (var i = 0; i < ratings.Length; i++)
        {
            var purchaser = i == 0 ? first : await PurchaserAsync(companyId);
            var at = baseTime.AddHours(i);
            var review = await SeedReviewAsync(productId, null, purchaser, ratings[i], at, $"Title {i}", $"Body {i}");
            seeded.Add((review.Id, ratings[i], at, $"Title {i}", $"Body {i}", purchaser.UserId));
        }

        // Unpublished and deleted rows must never appear in the list or the summary.
        var hiddenPurchaser = await PurchaserAsync(companyId);
        var hidden = await SeedReviewAsync(productId, null, hiddenPurchaser, 1, baseTime.AddHours(10), "Hidden", "Hidden body");
        await using (var db = _host.CreateContext())
        {
            await db.Reviews.Where(r => r.Id == hidden.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReviewStatus.Hidden));
        }

        var deletedPurchaser = await PurchaserAsync(companyId);
        await using (var db = _host.CreateContext())
        {
            var gone = Review.Create(productId, null, deletedPurchaser.ItemId, null, deletedPurchaser.UserId, 1, "Gone", "Gone body", "[]", baseTime.AddHours(11));
            db.Reviews.Add(gone);
            await db.SaveChangesAsync();
            db.Reviews.Remove(gone);
            await db.SaveChangesAsync();
        }

        var anonymous = _host.Anonymous();
        var page1 = await OkAsync(anonymous, $"/api/v1/products/{productId}/reviews?limit=2");
        page1.GetProperty("limit").GetInt32().Should().Be(2);
        var data1 = page1.GetProperty("data").EnumerateArray().ToArray();
        IdsOf(page1).Should().Equal(new[] { seeded[4].Id, seeded[3].Id }, "newest first");
        var next = page1.GetProperty("nextCursor").GetString();
        next.Should().NotBeNullOrEmpty();

        // Response equals the database row by row.
        await using (var db = _host.CreateContext())
        {
            foreach (var item in data1)
            {
                var stored = await db.Reviews.AsNoTracking().SingleAsync(r => r.Id == IdOf(item));
                item.GetProperty("rating").GetInt32().Should().Be(stored.Rating);
                item.GetProperty("title").GetString().Should().Be(stored.Title);
                item.GetProperty("body").GetString().Should().Be(stored.Body);
                item.GetProperty("createdAt").GetDateTimeOffset().Should().Be(stored.CreatedAt);
                item.GetProperty("author").GetProperty("verifiedPurchase").GetBoolean().Should().BeTrue();
                item.GetProperty("author").GetProperty("displayName").GetString().Should().NotBeNullOrEmpty();
            }

            // The summary equals a recomputation from the published rows (hidden and deleted excluded).
            var published = await db.Reviews.AsNoTracking()
                .Where(r => r.ProductId == productId && r.Status == ReviewStatus.Published)
                .Select(r => r.Rating).ToListAsync();
            published.Count.Should().Be(5, "the hidden and the deleted review are not published");
            var expectedAverage = Math.Round(published.Sum(r => (decimal)r) / published.Count, 2, MidpointRounding.AwayFromZero);
            var summary = page1.GetProperty("summary");
            summary.GetProperty("count").GetInt32().Should().Be(published.Count);
            summary.GetProperty("average").GetDecimal().Should().Be(expectedAverage);
            for (var star = 1; star <= 5; star++)
            {
                summary.GetProperty("distribution").GetProperty(star.ToString()).GetInt32().Should().Be(published.Count(r => r == star));
            }

            summary.GetProperty("average").GetDecimal().Should().Be(3.2m);
            summary.GetProperty("count").GetInt32().Should().Be(5);
            summary.GetProperty("distribution").GetProperty("4").GetInt32().Should().Be(2);
        }

        // Walk every page with the opaque cursor: no duplicate, no skipped row.
        var collected = new List<Guid>(IdsOf(page1));
        string? cursor = next;
        while (cursor is not null)
        {
            var page = await OkAsync(anonymous, $"/api/v1/products/{productId}/reviews?limit=2&cursor={Uri.EscapeDataString(cursor)}");
            var ids = IdsOf(page);
            ids.Should().NotContain(id => collected.Contains(id), "a cursor never duplicates a row");
            collected.AddRange(ids);
            cursor = page.GetProperty("nextCursor").GetString();
        }

        collected.Should().Equal(seeded[4].Id, seeded[3].Id, seeded[2].Id, seeded[1].Id, seeded[0].Id);

        // Rating filter: the list is filtered, the summary still describes all published rows.
        var rating4 = await OkAsync(anonymous, $"/api/v1/products/{productId}/reviews?rating=4");
        rating4.GetProperty("data").GetArrayLength().Should().Be(2);
        rating4.GetProperty("summary").GetProperty("count").GetInt32().Should().Be(5);

        // Sorts: newest (default), rating_desc, rating_asc.
        var desc = await OkAsync(anonymous, $"/api/v1/products/{productId}/reviews?sort=rating_desc");
        desc.GetProperty("data").EnumerateArray().Select(e => e.GetProperty("rating").GetInt32()).Should().Equal(5, 4, 4, 2, 1);
        var asc = await OkAsync(anonymous, $"/api/v1/products/{productId}/reviews?sort=rating_asc");
        asc.GetProperty("data").EnumerateArray().Select(e => e.GetProperty("rating").GetInt32()).Should().Equal(1, 2, 4, 4, 5);

        // withMedia keeps only rows that carry media ids.
        var mediaPurchaser = await PurchaserAsync(companyId);
        var mediaReview = await SeedReviewAsync(productId, null, mediaPurchaser, 3, baseTime.AddHours(20),
            "With media", "Has a photo", "[\"11111111-1111-1111-1111-111111111111\"]");
        var withMedia = await OkAsync(anonymous, $"/api/v1/products/{productId}/reviews?withMedia=true");
        IdsOf(withMedia).Should().Equal(mediaReview.Id);
    }

    [Fact]
    public async Task Company_review_list_is_cursor_paged_with_summary_and_a_masked_order_reference()
    {
        var (_, companyId) = await _host.CompanyAsync();
        var baseTime = new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);
        var ratings = new[] { 5, 3, 3, 1 };
        var seeded = new List<(Guid Id, int Rating, Purchaser Purchaser)>();

        for (var i = 0; i < ratings.Length; i++)
        {
            var purchaser = await PurchaserAsync(companyId);
            var review = await SeedReviewAsync(purchaser.ProductId, companyId, purchaser, ratings[i], baseTime.AddHours(i), null, $"Company body {i}");
            seeded.Add((review.Id, ratings[i], purchaser));
        }

        // A product-only review (no CompanyId) never reaches the company list or its summary.
        var productOnly = await PurchaserAsync(companyId);
        await SeedReviewAsync(productOnly.ProductId, null, productOnly, 1, baseTime.AddHours(10), null, "Product only");

        var anonymous = _host.Anonymous();
        var page1 = await OkAsync(anonymous, $"/api/v1/companies/{companyId}/reviews?limit=2");
        IdsOf(page1).Should().Equal(seeded[3].Id, seeded[2].Id);
        var firstName = page1.GetProperty("data")[0];
        firstName.GetProperty("authorDisplayName").GetString().Should().NotBeNullOrEmpty();
        var orderRef = firstName.GetProperty("orderRef").GetString();
        orderRef.Should().NotBeNullOrEmpty();
        var purchaserOfFirst = seeded[3].Purchaser;
        orderRef.Should().NotBe(purchaserOfFirst.OrderNumber, "orderRef must be masked, never the full order number");
        orderRef.Should().NotContain(purchaserOfFirst.OrderId.ToString("N"));
        orderRef.Should().Contain("****");

        var summary = page1.GetProperty("summary");
        summary.GetProperty("count").GetInt32().Should().Be(4, "the product-only review and no other row is counted");
        summary.GetProperty("average").GetDecimal().Should().Be(3m);
        summary.GetProperty("distribution").GetProperty("3").GetInt32().Should().Be(2);

        var collected = new List<Guid>(IdsOf(page1));
        string? cursor = page1.GetProperty("nextCursor").GetString();
        cursor.Should().NotBeNullOrEmpty();
        while (cursor is not null)
        {
            var page = await OkAsync(anonymous, $"/api/v1/companies/{companyId}/reviews?limit=2&cursor={Uri.EscapeDataString(cursor)}");
            var ids = IdsOf(page);
            ids.Should().NotContain(id => collected.Contains(id));
            collected.AddRange(ids);
            cursor = page.GetProperty("nextCursor").GetString();
        }

        collected.Should().Equal(seeded[3].Id, seeded[2].Id, seeded[1].Id, seeded[0].Id);

        var desc = await OkAsync(anonymous, $"/api/v1/companies/{companyId}/reviews?sort=rating_desc");
        desc.GetProperty("data").EnumerateArray().Select(e => e.GetProperty("rating").GetInt32()).Should().Equal(5, 3, 3, 1);
        var filtered = await OkAsync(anonymous, $"/api/v1/companies/{companyId}/reviews?rating=3");
        filtered.GetProperty("data").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task Cursor_never_duplicates_or_skips_rows_when_new_reviews_are_inserted_between_pages()
    {
        var (_, companyId) = await _host.CompanyAsync();
        var first = await PurchaserAsync(companyId);
        var productId = first.ProductId;
        var baseTime = new DateTimeOffset(2026, 12, 12, 8, 0, 0, TimeSpan.Zero);
        var seeded = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            var purchaser = i == 0 ? first : await PurchaserAsync(companyId);
            var review = await SeedReviewAsync(productId, null, purchaser, 5 - i, baseTime.AddHours(i));
            seeded.Add(review.Id);
        }

        var anonymous = _host.Anonymous();
        var page1 = await OkAsync(anonymous, $"/api/v1/products/{productId}/reviews?limit=2");
        IdsOf(page1).Should().Equal(seeded[4], seeded[3]);
        var cursor = page1.GetProperty("nextCursor").GetString();
        cursor.Should().NotBeNullOrEmpty();

        // A new review arrives between page 1 and page 2, at the head of the order.
        var newcomer = await PurchaserAsync(companyId);
        var fresh = await SeedReviewAsync(productId, null, newcomer, 5, baseTime.AddHours(100));

        var collected = new List<Guid>(IdsOf(page1));
        var page2 = await OkAsync(anonymous, $"/api/v1/products/{productId}/reviews?limit=2&cursor={Uri.EscapeDataString(cursor!)}");
        IdsOf(page2).Should().Equal(new[] { seeded[2], seeded[1] }, "the cursor resumes after the anchor; the new row is ahead of it");
        collected.AddRange(IdsOf(page2));
        var cursor2 = page2.GetProperty("nextCursor").GetString();
        cursor2.Should().NotBeNullOrEmpty();
        var page3 = await OkAsync(anonymous, $"/api/v1/products/{productId}/reviews?limit=2&cursor={Uri.EscapeDataString(cursor2!)}");
        IdsOf(page3).Should().Equal(seeded[0]);
        collected.AddRange(IdsOf(page3));
        page3.GetProperty("nextCursor").ValueKind.Should().Be(JsonValueKind.Null);

        collected.Should().Equal(seeded[4], seeded[3], seeded[2], seeded[1], seeded[0]);
        collected.Should().NotContain(fresh.Id);

        // A fresh listing without a cursor sees the new row at the head.
        var freshPage = await OkAsync(anonymous, $"/api/v1/products/{productId}/reviews?limit=2");
        IdsOf(freshPage).Should().Equal(fresh.Id, seeded[4]);
    }

    [Fact]
    public async Task Review_lists_reject_invalid_or_tampered_cursors_sorts_and_filters_with_400()
    {
        var (_, companyId) = await _host.CompanyAsync();
        var first = await PurchaserAsync(companyId);
        var productId = first.ProductId;
        var baseTime = new DateTimeOffset(2026, 12, 13, 7, 0, 0, TimeSpan.Zero);
        await SeedReviewAsync(productId, companyId, first, 5, baseTime);
        var second = await PurchaserAsync(companyId);
        await SeedReviewAsync(productId, companyId, second, 4, baseTime.AddHours(1));

        var other = await PurchaserAsync(companyId);
        await SeedReviewAsync(other.ProductId, companyId, other, 3, baseTime.AddHours(2));

        var anonymous = _host.Anonymous();
        var product = $"/api/v1/products/{productId}/reviews";
        var company = $"/api/v1/companies/{companyId}/reviews";

        // Valid cursor from limit=1, needed to prove tampering and cross-route replay.
        var firstPage = await OkAsync(anonymous, $"{product}?limit=1");
        var validCursor = firstPage.GetProperty("nextCursor").GetString();
        validCursor.Should().NotBeNullOrEmpty();
        var tampered = validCursor![..^1] + (validCursor[^1] == 'A' ? 'B' : 'A');

        await ExpectErrorAsync(anonymous, $"{product}?cursor=not-a-cursor", HttpStatusCode.BadRequest, "INVALID_CURSOR");
        await ExpectErrorAsync(anonymous, $"{product}?cursor={Uri.EscapeDataString(tampered)}", HttpStatusCode.BadRequest, "INVALID_CURSOR");
        await ExpectErrorAsync(anonymous, $"{product}?limit=1&sort=rating_desc&cursor={Uri.EscapeDataString(validCursor)}", HttpStatusCode.BadRequest, "INVALID_CURSOR");
        await ExpectErrorAsync(anonymous, $"/api/v1/products/{other.ProductId}/reviews?limit=1&cursor={Uri.EscapeDataString(validCursor)}", HttpStatusCode.BadRequest, "INVALID_CURSOR");
        await ExpectErrorAsync(anonymous, $"{company}?cursor={Uri.EscapeDataString(validCursor)}", HttpStatusCode.BadRequest, "INVALID_CURSOR");

        await ExpectErrorAsync(anonymous, $"{product}?sort=bogus", HttpStatusCode.BadRequest, "INVALID_SORT");
        await ExpectErrorAsync(anonymous, $"{product}?sort=helpful", HttpStatusCode.BadRequest, "INVALID_SORT");
        await ExpectErrorAsync(anonymous, $"{company}?sort=bogus", HttpStatusCode.BadRequest, "INVALID_SORT");
        await ExpectErrorAsync(anonymous, $"{product}?rating=0", HttpStatusCode.BadRequest, "INVALID_FILTER");
        await ExpectErrorAsync(anonymous, $"{product}?rating=6", HttpStatusCode.BadRequest, "INVALID_FILTER");
        await ExpectErrorAsync(anonymous, $"{product}?limit=0", HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        await ExpectErrorAsync(anonymous, $"{product}?limit=101", HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        await ExpectErrorAsync(anonymous, "/api/v1/products/11111111-1111-1111-1111-111111111111/reviews", HttpStatusCode.NotFound, "NOT_FOUND");
        await ExpectErrorAsync(anonymous, "/api/v1/companies/11111111-1111-1111-1111-111111111111/reviews", HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Refund_estimate_is_only_a_snapshot_and_never_presented_as_refundable_or_used_to_move_money()
    {
        var customer = await _host.ActorAsync([RoleCodes.Customer]);
        var (vendor, companyId) = await _host.CompanyAsync();
        var seed = await _host.DeliveredOrderAsync(customer.UserId, companyId, quantity: 2);
        var admin = await _host.ActorAsync([RoleCodes.Admin]);

        var createBody = new
        {
            orderId = seed.OrderId,
            items = new[] { new { orderItemId = seed.ItemId, quantity = 1, reason = "Damaged", note = "Arrived damaged", condition = (string?)null } },
            evidenceFileAssetIds = Array.Empty<Guid>(),
            preferredResolution = "Refund",
            pickupAddressId = (Guid?)null,
        };
        var created = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/returns", createBody);
        var createdText = await created.Content.ReadAsStringAsync();
        created.StatusCode.Should().Be(HttpStatusCode.Created, createdText);
        createdText.Should().NotContain("\"refundAmount\"", "the snapshot estimate is never named like a refundable amount");
        createdText.Should().NotContain("refundable", "the estimate is never presented as refundable");
        var createdJson = await S11Http.JsonAsync(created);
        var returnId = createdJson.GetProperty("summary").GetProperty("id").GetGuid();
        createdJson.GetProperty("summary").GetProperty("status").GetString().Should().Be("Requested");
        createdJson.GetProperty("summary").GetProperty("estimatedRefundAmount").GetDecimal().Should().Be(100m);
        createdJson.GetProperty("items")[0].GetProperty("estimatedRefundAmount").GetDecimal().Should().Be(100m);
        createdJson.GetProperty("refund").ValueKind.Should().Be(JsonValueKind.Null, "no Refund row exists");
        createdJson.GetProperty("summary").TryGetProperty("refundId", out _).Should().BeFalse();

        // Walk the return to Received, then try to accept the inspection (gated POLICY_TBD).
        (await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/approve")).StatusCode.Should().Be(HttpStatusCode.OK);
        var shipped = await S11Http.SendAsync(customer.Client, HttpMethod.Post, $"/api/v1/returns/{returnId}/ship", new { carrier = "Carrier", trackingReference = "TRACK-1" });
        shipped.StatusCode.Should().Be(HttpStatusCode.OK, await shipped.Content.ReadAsStringAsync());
        var received = await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/receive");
        received.StatusCode.Should().Be(HttpStatusCode.OK, await received.Content.ReadAsStringAsync());
        var inspect = await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/inspect", new { condition = "Good", accepted = true, reason = (string?)null });
        inspect.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S11Http.JsonAsync(inspect)).GetProperty("code").GetString().Should().Be("POLICY_TBD");

        // Every read of the return keeps the estimate a snapshot: customer, vendor and admin.
        foreach (var client in new[] { customer.Client, vendor.Client, admin.Client })
        {
            var response = await client.GetAsync($"/api/v1/returns/{returnId}");
            var text = await response.Content.ReadAsStringAsync();
            response.StatusCode.Should().Be(HttpStatusCode.OK, text);
            text.Should().NotContain("\"refundAmount\"");
            text.Should().NotContain("refundable");
            var json = JsonDocument.Parse(text).RootElement.Clone();
            json.GetProperty("summary").GetProperty("status").GetString().Should().Be("Received");
            json.GetProperty("summary").GetProperty("estimatedRefundAmount").GetDecimal().Should().Be(100m);
            json.GetProperty("refund").ValueKind.Should().Be(JsonValueKind.Null, "no approved or refundable amount is presented");
        }

        // Nothing moved money: no Refund row, no ledger row, no RefundId on the return.
        await using (var db = _host.CreateContext())
        {
            var row = await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == returnId);
            row.RefundId.Should().BeNull();
            row.Status.Should().Be(ReturnRequestStatus.Received);
            (await db.Refunds.CountAsync(r => r.OrderId == seed.OrderId)).Should().Be(0);
            (await db.FinancialTransactions.CountAsync(t => t.OrderId == seed.OrderId)).Should().Be(0);
        }
    }
}
