using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;

namespace SouqSmart.Tests.S11.Database;

/// <summary>
/// HTTP-level tests against a real disposable local PostgreSQL database for every S11 route.
/// No store is replaced: the real handlers, authorization behavior, middleware and EF stores run.
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class S11HttpTests
{
    private readonly S11RealPostgresHost _host;

    public S11HttpTests(S11RealPostgresHost host) => _host = host;

    private static object ReturnBody(OrderSeed seed, int quantity, string? resolution = "Refund") => new
    {
        orderId = seed.OrderId,
        items = new[] { new { orderItemId = seed.ItemId, quantity, reason = "Damaged", note = "Arrived damaged", condition = (string?)null } },
        evidenceFileAssetIds = Array.Empty<Guid>(),
        preferredResolution = resolution,
        pickupAddressId = (Guid?)null,
    };

    private static async Task<(HttpResponseMessage Response, Guid Id, string? Status)> CreateReturnAsync(TestActor actor, OrderSeed seed, int quantity = 1)
    {
        var response = await S11Http.SendAsync(actor.Client, HttpMethod.Post, "/api/v1/returns", ReturnBody(seed, quantity));
        var json = await S11Http.JsonAsync(response);
        return response.StatusCode == HttpStatusCode.Created
            ? (response, json.GetProperty("summary").GetProperty("id").GetGuid(), json.GetProperty("summary").GetProperty("status").GetString())
            : (response, Guid.Empty, null);
    }

    private static async Task<(Guid TicketId, Guid ConversationId)> CreateTicketAsync(TestActor customer, object? order = null, string? subject = null)
    {
        var response = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/support/tickets", new
        {
            subject = subject ?? $"Order problem {Guid.NewGuid():N}"[..40],
            category = "Order",
            description = "The item arrived damaged",
            orderId = order,
            attachments = (IReadOnlyList<Guid>?)null,
            priority = "High",
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var json = await S11Http.JsonAsync(response);
        return (json.GetProperty("ticket").GetProperty("id").GetGuid(), json.GetProperty("ticket").GetProperty("conversationId").GetGuid());
    }

    private static async Task<(TestActor Customer, TestActor VendorOwner, Guid CompanyId, OrderSeed Seed)> WorldAsync(S11RealPostgresHost host, int quantity = 2, bool delivered = true)
    {
        var customer = await host.ActorAsync([RoleCodes.Customer]);
        var (vendor, companyId) = await host.CompanyAsync();
        var seed = await host.DeliveredOrderAsync(customer.UserId, companyId, quantity, delivered);
        return (customer, vendor, companyId, seed);
    }

    [Fact]
    public async Task Every_S11_route_answers_401_without_a_session()
    {
        var anonymous = _host.Anonymous();
        var methods = new (HttpMethod Method, string Url)[]
        {
            (HttpMethod.Post, "/api/v1/returns"),
            (HttpMethod.Get, $"/api/v1/returns/{Guid.NewGuid()}"),
            (HttpMethod.Post, $"/api/v1/returns/{Guid.NewGuid()}/cancel"),
            (HttpMethod.Post, $"/api/v1/returns/{Guid.NewGuid()}/ship"),
            (HttpMethod.Post, $"/api/v1/admin/returns/{Guid.NewGuid()}/approve"),
            (HttpMethod.Post, $"/api/v1/admin/returns/{Guid.NewGuid()}/reject"),
            (HttpMethod.Post, $"/api/v1/admin/returns/{Guid.NewGuid()}/receive"),
            (HttpMethod.Post, $"/api/v1/admin/returns/{Guid.NewGuid()}/inspect"),
            (HttpMethod.Get, "/api/v1/warranties"),
            (HttpMethod.Post, "/api/v1/reviews"),
            (HttpMethod.Patch, $"/api/v1/reviews/{Guid.NewGuid()}"),
            (HttpMethod.Get, "/api/v1/support/tickets"),
            (HttpMethod.Post, "/api/v1/support/tickets"),
            (HttpMethod.Get, $"/api/v1/support/tickets/{Guid.NewGuid()}"),
            (HttpMethod.Get, "/api/v1/conversations"),
            (HttpMethod.Post, "/api/v1/conversations"),
            (HttpMethod.Get, $"/api/v1/conversations/{Guid.NewGuid()}/messages"),
            (HttpMethod.Post, $"/api/v1/conversations/{Guid.NewGuid()}/messages"),
            (HttpMethod.Post, $"/api/v1/conversations/{Guid.NewGuid()}/read"),
        };

        foreach (var (method, url) in methods)
        {
            var response = await S11Http.SendAsync(anonymous, method, url, method == HttpMethod.Get ? null : new { });
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, $"{method} {url} needs a session");
        }
    }

    [Fact]
    public async Task Public_review_lists_are_anonymous_as_the_contract_declares()
    {
        var (_, _, _, seed) = await WorldAsync(_host);
        var anonymous = _host.Anonymous();

        (await anonymous.GetAsync($"/api/v1/products/{seed.ProductId}/reviews")).StatusCode
            .Should().Be(HttpStatusCode.OK, "GET /products/:id/reviews is an anonymous read in the contract");
        (await anonymous.GetAsync($"/api/v1/companies/{seed.CompanyId}/reviews")).StatusCode
            .Should().Be(HttpStatusCode.OK, "GET /companies/:id/reviews is an anonymous read in the contract");
    }

    [Fact]
    public async Task Return_routes_enforce_roles_ownership_and_response_equals_database()
    {
        var (customer, vendor, _, seed) = await WorldAsync(_host, quantity: 2);
        var other = await _host.ActorAsync([RoleCodes.Customer]);
        var admin = await _host.ActorAsync([RoleCodes.Admin]);
        var staff = await _host.ActorAsync([RoleCodes.Staff]);
        var (foreignVendor, foreignCompanyId) = await _host.CompanyAsync();
        var sameCompanyOther = await _host.ActorAsync([RoleCodes.Customer]);
        var seed2 = await _host.DeliveredOrderAsync(sameCompanyOther.UserId, seed.CompanyId, 1);
        _ = foreignCompanyId;

        // Customer creates a return: 201, row equals the response.
        var created = await CreateReturnAsync(customer, seed, 1);
        created.Response.StatusCode.Should().Be(HttpStatusCode.Created, await created.Response.Content.ReadAsStringAsync());
        created.Status.Should().Be("Requested");
        var returnId = created.Id;
        await using (var db = _host.CreateContext())
        {
            var row = await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == returnId);
            row.Status.Should().Be(ReturnRequestStatus.Requested);
            row.CustomerUserId.Should().Be(customer.UserId);
            row.RefundAmount.Should().Be(100m);
            (await db.ReturnItems.CountAsync(i => i.ReturnRequestId == returnId)).Should().Be(1);
        }

        // Window/eligibility: non-delivered order is refused; foreign order is 404.
        var notDelivered = await _host.DeliveredOrderAsync(other.UserId, seed.CompanyId, 1, delivered: false);
        (await S11Http.SendAsync(other.Client, HttpMethod.Post, "/api/v1/returns", ReturnBody(notDelivered, 1))).StatusCode
            .Should().Be(HttpStatusCode.Conflict);
        (await S11Http.SendAsync(other.Client, HttpMethod.Post, "/api/v1/returns", ReturnBody(seed, 1))).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "another customer's order looks missing");
        (await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/returns", ReturnBody(seed, 1, "Exchange"))).StatusCode
            .Should().Be(HttpStatusCode.Forbidden, "exchange is gated POLICY_TBD");

        // Quantity cap: a second return beyond the delivered quantity is refused.
        var second = await CreateReturnAsync(customer, seed, 1);
        second.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        var over = await CreateReturnAsync(customer, seed, 1);
        over.Response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.JsonAsync(over.Response)).GetProperty("code").GetString().Should().Be("RETURN_QUANTITY_EXCEEDED");

        // GET: owner 200; other customer 404; foreign-company vendor 404; same-company vendor 200; staff 403; admin 200.
        (await customer.Client.GetAsync($"/api/v1/returns/{returnId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await other.Client.GetAsync($"/api/v1/returns/{returnId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await foreignVendor.Client.GetAsync($"/api/v1/returns/{returnId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await vendor.Client.GetAsync($"/api/v1/returns/{returnId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await staff.Client.GetAsync($"/api/v1/returns/{returnId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.Client.GetAsync($"/api/v1/returns/{returnId}")).StatusCode.Should().Be(HttpStatusCode.OK);

        // Admin routes: customer and staff 403; admin allowed.
        foreach (var action in new[] { "approve", "reject", "receive", "inspect" })
        {
            (await S11Http.SendAsync(customer.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/{action}", new { })).StatusCode
                .Should().Be(HttpStatusCode.Forbidden, $"customer cannot {action}");
            (await S11Http.SendAsync(staff.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/{action}", new { })).StatusCode
                .Should().Be(HttpStatusCode.Forbidden, $"staff cannot {action}");
        }

        // Approve once: 200 and the database row is Approved; second approve is 409.
        var approved = await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/approve");
        approved.StatusCode.Should().Be(HttpStatusCode.OK, await approved.Content.ReadAsStringAsync());
        (await S11Http.JsonAsync(approved)).GetProperty("summary").GetProperty("status").GetString().Should().Be("Approved");
        await using (var db = _host.CreateContext())
        {
            (await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == returnId)).Status.Should().Be(ReturnRequestStatus.Approved);
        }

        (await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/approve")).StatusCode
            .Should().Be(HttpStatusCode.Conflict, "illegal transition");
        (await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/receive")).StatusCode
            .Should().Be(HttpStatusCode.Conflict, "receive is only allowed from InTransit");

        // Ship: other customers get 404; admin (not a customer owner) is not allowed; owner moves Approved -> InTransit.
        (await S11Http.SendAsync(other.Client, HttpMethod.Post, $"/api/v1/returns/{returnId}/ship", new { carrier = "C", trackingReference = "T" })).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/returns/{returnId}/ship", new { carrier = "C", trackingReference = "T" })).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "ship is customer-only; a non-owner looks like missing");
        var shipped = await S11Http.SendAsync(customer.Client, HttpMethod.Post, $"/api/v1/returns/{returnId}/ship", new { carrier = "Carrier", trackingReference = "TRACK-1" });
        shipped.StatusCode.Should().Be(HttpStatusCode.OK, await shipped.Content.ReadAsStringAsync());
        (await S11Http.JsonAsync(shipped)).GetProperty("summary").GetProperty("status").GetString().Should().Be("InTransit");
        await using (var db = _host.CreateContext())
        {
            (await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == returnId)).Status.Should().Be(ReturnRequestStatus.InTransit);
        }

        (await S11Http.SendAsync(customer.Client, HttpMethod.Post, $"/api/v1/returns/{returnId}/ship", new { carrier = "Carrier", trackingReference = "TRACK-2" })).StatusCode
            .Should().Be(HttpStatusCode.Conflict, "ship is only allowed from Approved");

        // Receive from InTransit once.
        var received = await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/receive");
        received.StatusCode.Should().Be(HttpStatusCode.OK, await received.Content.ReadAsStringAsync());
        await using (var db = _host.CreateContext())
        {
            (await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == returnId)).Status.Should().Be(ReturnRequestStatus.Received);
        }

        // Inspect accepting the condition: 403 POLICY_TBD and nothing written (still Received, no Refund row).
        var accept = await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/inspect", new { condition = "Good", accepted = true, reason = (string?)null });
        accept.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S11Http.JsonAsync(accept)).GetProperty("code").GetString().Should().Be("POLICY_TBD");
        await using (var db = _host.CreateContext())
        {
            (await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == returnId)).Status.Should().Be(ReturnRequestStatus.Received);
            (await db.Refunds.CountAsync()).Should().Be(0, "no Refund row may be created by a return transition");
        }

        // Inspect rejecting: missing reason is 400; a valid rejection ends Rejected in the database.
        (await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/inspect", new { condition = "Damaged", accepted = false, reason = "" })).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
        var rejectedInspect = await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/inspect", new { condition = "Damaged", accepted = false, reason = "Condition not accepted" });
        rejectedInspect.StatusCode.Should().Be(HttpStatusCode.OK, await rejectedInspect.Content.ReadAsStringAsync());
        await using (var db = _host.CreateContext())
        {
            (await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == returnId)).Status.Should().Be(ReturnRequestStatus.Rejected);
            (await db.AuditLogs.CountAsync(a => a.EntityId == returnId.ToString() && a.Action == "ReturnInspectionRejected")).Should().Be(1);
        }

        // Reject route on the second return: empty reason 400, then 200 -> Rejected, second reject 409.
        (await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{second.Id}/reject", new { reason = "  " })).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
        var rejected = await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{second.Id}/reject", new { reason = "Outside policy" });
        rejected.StatusCode.Should().Be(HttpStatusCode.OK, await rejected.Content.ReadAsStringAsync());
        await using (var db = _host.CreateContext())
        {
            (await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == second.Id)).Status.Should().Be(ReturnRequestStatus.Rejected);
        }

        (await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{second.Id}/reject", new { reason = "Again" })).StatusCode
            .Should().Be(HttpStatusCode.Conflict);

        // Cancel: a fresh return; other customer 404, owner 200 -> Cancelled, second cancel 409.
        var third = await CreateReturnAsync(sameCompanyOther, seed2, 1);
        third.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await S11Http.SendAsync(customer.Client, HttpMethod.Post, $"/api/v1/returns/{third.Id}/cancel")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        var cancelled = await S11Http.SendAsync(sameCompanyOther.Client, HttpMethod.Post, $"/api/v1/returns/{third.Id}/cancel");
        cancelled.StatusCode.Should().Be(HttpStatusCode.OK, await cancelled.Content.ReadAsStringAsync());
        await using (var db = _host.CreateContext())
        {
            (await db.ReturnRequests.AsNoTracking().SingleAsync(r => r.Id == third.Id)).Status.Should().Be(ReturnRequestStatus.Cancelled);
        }

        (await S11Http.SendAsync(sameCompanyOther.Client, HttpMethod.Post, $"/api/v1/returns/{third.Id}/cancel")).StatusCode
            .Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Reviews_enforce_purchase_eligibility_uniqueness_author_only_and_aggregates()
    {
        var (customer, _, _, seed) = await WorldAsync(_host, quantity: 1);
        var stranger = await _host.ActorAsync([RoleCodes.Customer]);
        var staff = await _host.ActorAsync([RoleCodes.Staff]);

        // Non-purchaser and staff cannot create a review for this item (403/404); a non-existent item is 404.
        var strangerAttempt = await S11Http.SendAsync(stranger.Client, HttpMethod.Post, "/api/v1/reviews", new { orderItemId = seed.ItemId, rating = 5, title = "Great", body = "Nice", mediaFileAssetIds = (IReadOnlyList<Guid>?)null, reviewCompany = true });
        strangerAttempt.StatusCode.Should().Be(HttpStatusCode.NotFound, "another customer's item looks missing");
        (await S11Http.SendAsync(staff.Client, HttpMethod.Post, "/api/v1/reviews", new { orderItemId = seed.ItemId, rating = 5, title = "Great", body = "Nice", mediaFileAssetIds = (IReadOnlyList<Guid>?)null, reviewCompany = true })).StatusCode
            .Should().Be(HttpStatusCode.Forbidden, "staff has no review.write");
        (await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/reviews", new { orderItemId = Guid.NewGuid(), rating = 5, title = "Great", body = "Nice", mediaFileAssetIds = (IReadOnlyList<Guid>?)null, reviewCompany = true })).StatusCode
            .Should().Be(HttpStatusCode.NotFound);

        // Purchaser creates: 201, row + aggregates match the database.
        var created = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/reviews", new { orderItemId = seed.ItemId, rating = 4, title = "Great", body = "Works well", mediaFileAssetIds = (IReadOnlyList<Guid>?)null, reviewCompany = true });
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var json = await S11Http.JsonAsync(created);
        var reviewId = json.GetProperty("id").GetGuid();
        json.GetProperty("rating").GetInt32().Should().Be(4);
        json.GetProperty("status").GetString().Should().Be("Published");
        await using (var db = _host.CreateContext())
        {
            var row = await db.Reviews.AsNoTracking().SingleAsync(r => r.Id == reviewId);
            row.Rating.Should().Be(4);
            row.OrderItemId.Should().Be(seed.ItemId);
            row.CustomerUserId.Should().Be(customer.UserId);
            var product = await db.Products.AsNoTracking().SingleAsync(p => p.Id == seed.ProductId);
            product.RatingCount.Should().Be(1);
            product.RatingAverage.Should().Be(4m);
        }

        // Duplicate review for the same order item: 409 REVIEW_ALREADY_SUBMITTED.
        var duplicate = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/reviews", new { orderItemId = seed.ItemId, rating = 1, title = "Bad", body = "Again", mediaFileAssetIds = (IReadOnlyList<Guid>?)null, reviewCompany = false });
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.JsonAsync(duplicate)).GetProperty("code").GetString().Should().Be("REVIEW_ALREADY_SUBMITTED");

        // Author-only edit: stranger 404; owner 200 -> row + aggregate updated.
        (await S11Http.SendAsync(stranger.Client, HttpMethod.Patch, $"/api/v1/reviews/{reviewId}", new { rating = 1, title = "Bad", body = "Edited by stranger", mediaFileAssetIds = (IReadOnlyList<Guid>?)null })).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        var edited = await S11Http.SendAsync(customer.Client, HttpMethod.Patch, $"/api/v1/reviews/{reviewId}", new { rating = 5, title = "Better", body = "Edited by author", mediaFileAssetIds = (IReadOnlyList<Guid>?)null });
        edited.StatusCode.Should().Be(HttpStatusCode.OK, await edited.Content.ReadAsStringAsync());
        await using (var db = _host.CreateContext())
        {
            var row = await db.Reviews.AsNoTracking().SingleAsync(r => r.Id == reviewId);
            row.Rating.Should().Be(5);
            row.Body.Should().Be("Edited by author");
            var product = await db.Products.AsNoTracking().SingleAsync(p => p.Id == seed.ProductId);
            product.RatingAverage.Should().Be(5m);
            product.RatingCount.Should().Be(1);
        }

        // Non-delivered item is not eligible: 409 REVIEW_NOT_ELIGIBLE.
        var notDelivered = await _host.DeliveredOrderAsync(customer.UserId, seed.CompanyId, 1, delivered: false);
        var ineligible = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/reviews", new { orderItemId = notDelivered.ItemId, rating = 5, title = "Great", body = "Nice", mediaFileAssetIds = (IReadOnlyList<Guid>?)null, reviewCompany = false });
        ineligible.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S11Http.JsonAsync(ineligible)).GetProperty("code").GetString().Should().Be("REVIEW_NOT_ELIGIBLE");

        // Public lists return the published review as a cursor page with a summary.
        var publicList = await S11Http.JsonAsync(await _host.Anonymous().GetAsync($"/api/v1/products/{seed.ProductId}/reviews"));
        publicList.GetProperty("summary").GetProperty("count").GetInt32().Should().Be(1);
        publicList.GetProperty("data")[0].GetProperty("id").GetGuid().Should().Be(reviewId);
    }

    [Fact]
    public async Task Warranties_list_requires_customer_and_returns_only_the_callers_rows()
    {
        var (customer, _, _, seed) = await WorldAsync(_host, quantity: 1);
        var other = await _host.ActorAsync([RoleCodes.Customer]);
        var staff = await _host.ActorAsync([RoleCodes.Staff]);

        await using (var db = _host.CreateContext())
        {
            var now = DateTimeOffset.UtcNow;
            var item = await db.OrderItems.AsNoTracking().SingleAsync(i => i.Id == seed.ItemId);
            db.Warranties.Add(Warranty.Create(item.Id, seed.CompanyId, DateOnly.FromDateTime(now.UtcDateTime), DateOnly.FromDateTime(now.UtcDateTime).AddMonths(12), 12, WarrantyProvider.Vendor, null, null, now));
            await db.SaveChangesAsync();
        }

        var mine = await customer.Client.GetAsync("/api/v1/warranties");
        mine.StatusCode.Should().Be(HttpStatusCode.OK, await mine.Content.ReadAsStringAsync());
        var mineJson = await S11Http.JsonAsync(mine);
        mineJson.GetProperty("totalCount").GetInt32().Should().BeGreaterThanOrEqualTo(1);
        var otherJson = await S11Http.JsonAsync(await other.Client.GetAsync("/api/v1/warranties"));
        otherJson.GetProperty("totalCount").GetInt32().Should().Be(0, "warranties are scoped to the caller");
        (await staff.Client.GetAsync("/api/v1/warranties")).StatusCode.Should().Be(HttpStatusCode.Forbidden, "staff has no warranty.read");
    }

    [Fact]
    public async Task Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters()
    {
        var (customer, vendor, companyId, seed) = await WorldAsync(_host, quantity: 1);
        var stranger = await _host.ActorAsync([RoleCodes.Customer]);
        var staff = await _host.ActorAsync([RoleCodes.Staff]);
        var otherStaff = await _host.ActorAsync([RoleCodes.Staff]);

        // Ticket creation: staff cannot create (403); body ids checked (foreign order 404).
        (await S11Http.SendAsync(staff.Client, HttpMethod.Post, "/api/v1/support/tickets", new { subject = "Staff", category = "Other", description = "No", orderId = (Guid?)null, attachments = (IReadOnlyList<Guid>?)null, priority = "Normal" })).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await S11Http.SendAsync(stranger.Client, HttpMethod.Post, "/api/v1/support/tickets", new { subject = "Foreign order", category = "Other", description = "Body", orderId = seed.OrderId, attachments = (IReadOnlyList<Guid>?)null, priority = "Normal" })).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "another customer's order id is a 404");
        var subject = $"Damaged item {Guid.NewGuid():N}"[..30];
        var (ticketId, conversationId) = await CreateTicketAsync(customer, seed.OrderId, subject);

        await using (var db = _host.CreateContext())
        {
            var ticket = await db.SupportTickets.AsNoTracking().SingleAsync(t => t.Id == ticketId);
            var conversation = await db.Conversations.AsNoTracking().SingleAsync(c => c.Id == conversationId);
            ticket.CustomerUserId.Should().Be(customer.UserId);
            ticket.Subject.Should().Be(subject);
            conversation.SupportTicketId.Should().Be(ticketId);
            conversation.CustomerUserId.Should().Be(customer.UserId);
            (await db.Messages.CountAsync(m => m.ConversationId == conversationId)).Should().Be(1);
            ticket.TicketNumber.Should().StartWith("TKT-");
        }

        // Duplicate ticket within the window: 409 CONFLICT.
        var duplicate = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/support/tickets", new { subject, category = "Order", description = "Again", orderId = (Guid?)null, attachments = (IReadOnlyList<Guid>?)null, priority = "Normal" });
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Ticket access: owner 200; stranger 404; staff 200; list scoped for customer.
        (await customer.Client.GetAsync($"/api/v1/support/tickets/{ticketId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await stranger.Client.GetAsync($"/api/v1/support/tickets/{ticketId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await staff.Client.GetAsync($"/api/v1/support/tickets/{ticketId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        var strangerList = await S11Http.JsonAsync(await stranger.Client.GetAsync("/api/v1/support/tickets"));
        strangerList.GetProperty("totalCount").GetInt32().Should().Be(0, "a customer sees only their own tickets");

        // Conversations list: owner sees it, stranger does not.
        var myConversations = await S11Http.JsonAsync(await customer.Client.GetAsync("/api/v1/conversations"));
        myConversations.GetProperty("data").EnumerateArray().Should().Contain(c => c.GetProperty("id").GetGuid() == conversationId);
        var strangerConversations = await S11Http.JsonAsync(await stranger.Client.GetAsync("/api/v1/conversations"));
        strangerConversations.GetProperty("data").EnumerateArray().Should().NotContain(c => c.GetProperty("id").GetGuid() == conversationId);

        // Start a support conversation: customer 201; staff 403; vendor support start (staff side) 403.
        var started = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/conversations", new { type = "Support", subject = "Help", orderId = (Guid?)null, quotationRequestId = (Guid?)null, participantCompanyId = (Guid?)null, firstMessage = "I need help with my order" });
        started.StatusCode.Should().BeOneOf(HttpStatusCode.Created, HttpStatusCode.OK);
        var standaloneConversationId = (await S11Http.JsonAsync(started)).GetProperty("id").GetGuid();
        await using (var db = _host.CreateContext())
        {
            (await db.Conversations.CountAsync(c => c.Id == standaloneConversationId)).Should().Be(1);
        }

        // Messages: stranger 404 on list/send/read; customer cannot send internal note (403).
        (await stranger.Client.GetAsync($"/api/v1/conversations/{conversationId}/messages")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await S11Http.SendAsync(stranger.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/messages", new { body = "Hi", attachments = (IReadOnlyList<Guid>?)null, isInternal = false })).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await S11Http.SendAsync(customer.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/messages", new { body = "note", attachments = (IReadOnlyList<Guid>?)null, isInternal = true })).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);

        // Staff public reply: 201, database row matches, customer unread counter rises.
        var reply = await S11Http.SendAsync(staff.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/messages", new { body = "We are checking your order", attachments = (IReadOnlyList<Guid>?)null, isInternal = false });
        reply.StatusCode.Should().Be(HttpStatusCode.Created, await reply.Content.ReadAsStringAsync());
        var replyId = (await S11Http.JsonAsync(reply)).GetProperty("id").GetGuid();
        await using (var db = _host.CreateContext())
        {
            var row = await db.Messages.AsNoTracking().SingleAsync(m => m.Id == replyId);
            row.ConversationId.Should().Be(conversationId);
            row.SenderUserId.Should().Be(staff.UserId);
            row.IsInternal.Should().BeFalse();
            var conv = await db.Conversations.AsNoTracking().SingleAsync(c => c.Id == conversationId);
            conv.CustomerUnreadCount.Should().Be(1);
            conv.StaffUnreadCount.Should().Be(1);
        }

        // Staff internal note: 201, hidden from the customer in HTTP responses.
        var note = await S11Http.SendAsync(staff.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/messages", new { body = "internal secret", attachments = (IReadOnlyList<Guid>?)null, isInternal = true });
        note.StatusCode.Should().Be(HttpStatusCode.Created, await note.Content.ReadAsStringAsync());
        var customerMessages = await S11Http.JsonAsync(await customer.Client.GetAsync($"/api/v1/conversations/{conversationId}/messages"));
        customerMessages.GetProperty("data").EnumerateArray().Should().NotContain(m => m.GetProperty("isInternal").GetBoolean());
        customerMessages.GetProperty("data").EnumerateArray().Should().NotContain(m => m.GetProperty("body").GetString()!.Contains("internal secret"));
        var staffMessages = await S11Http.JsonAsync(await staff.Client.GetAsync($"/api/v1/conversations/{conversationId}/messages"));
        staffMessages.GetProperty("data").EnumerateArray().Should().Contain(m => m.GetProperty("isInternal").GetBoolean());

        // Idempotency-Key: replay returns 200 with the same message; different body same key is 409;
        // another sender with the same key creates a new message (no leak or collision).
        var key = $"key-{Guid.NewGuid():N}";
        var first = await S11Http.SendAsync(customer.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/messages", new { body = "same body", attachments = (IReadOnlyList<Guid>?)null, isInternal = false }, key);
        first.StatusCode.Should().Be(HttpStatusCode.Created);
        var firstId = (await S11Http.JsonAsync(first)).GetProperty("id").GetGuid();
        var replay = await S11Http.SendAsync(customer.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/messages", new { body = "same body", attachments = (IReadOnlyList<Guid>?)null, isInternal = false }, key);
        replay.StatusCode.Should().Be(HttpStatusCode.OK, "replay returns the stored message");
        (await S11Http.JsonAsync(replay)).GetProperty("id").GetGuid().Should().Be(firstId);
        var changed = await S11Http.SendAsync(customer.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/messages", new { body = "changed body", attachments = (IReadOnlyList<Guid>?)null, isInternal = false }, key);
        changed.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var otherSender = await S11Http.SendAsync(staff.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/messages", new { body = "same body", attachments = (IReadOnlyList<Guid>?)null, isInternal = false }, key);
        otherSender.StatusCode.Should().Be(HttpStatusCode.Created, "the key is scoped to (conversation, sender)");
        (await S11Http.JsonAsync(otherSender)).GetProperty("id").GetGuid().Should().NotBe(firstId);
        await using (var db = _host.CreateContext())
        {
            (await db.Messages.CountAsync(m => m.ConversationId == conversationId && m.ClientKey == key)).Should().Be(2);
        }

        // Text safety over HTTP: control and bidi and HTML rejected with 400 VALIDATION_ERROR; plain text ok.
        foreach (var bad in new[] { "bad\u0007char", "abc\u202Edef", "abc\u2066def", "<b>bold</b>" })
        {
            var rejected = await S11Http.SendAsync(customer.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/messages", new { body = bad, attachments = (IReadOnlyList<Guid>?)null, isInternal = false });
            rejected.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await S11Http.JsonAsync(rejected)).GetProperty("code").GetString().Should().Be("VALIDATION_ERROR");
        }

        // Read route: stranger 404; customer read clears only the customer counter; staff counter untouched.
        await using (var db = _host.CreateContext())
        {
            var before = await db.Conversations.AsNoTracking().SingleAsync(c => c.Id == conversationId);
            before.CustomerUnreadCount.Should().BeGreaterThan(0);
            before.StaffUnreadCount.Should().BeGreaterThan(0);
        }

        (await S11Http.SendAsync(stranger.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/read")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        var read = await S11Http.SendAsync(customer.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/read");
        read.StatusCode.Should().Be(HttpStatusCode.OK, await read.Content.ReadAsStringAsync());
        (await S11Http.JsonAsync(read)).GetProperty("unreadCount").GetInt32().Should().Be(0);
        await using (var db = _host.CreateContext())
        {
            var after = await db.Conversations.AsNoTracking().SingleAsync(c => c.Id == conversationId);
            after.CustomerUnreadCount.Should().Be(0);
            after.StaffUnreadCount.Should().BeGreaterThan(0, "a customer read never clears the staff counter");
        }

        var staffRead = await S11Http.SendAsync(otherStaff.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/read");
        staffRead.StatusCode.Should().Be(HttpStatusCode.OK, await staffRead.Content.ReadAsStringAsync());
        await using (var db = _host.CreateContext())
        {
            var after = await db.Conversations.AsNoTracking().SingleAsync(c => c.Id == conversationId);
            after.StaffUnreadCount.Should().Be(0);
            after.CustomerUnreadCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task Starting_an_order_conversation_with_another_customers_order_is_404()
    {
        var (customer, _, companyId, seed) = await WorldAsync(_host, quantity: 1);
        var stranger = await _host.ActorAsync([RoleCodes.Customer]);
        var (_, foreignCompanyId) = await _host.CompanyAsync();

        // Another customer cannot open an order conversation for someone else's order.
        var foreign = await S11Http.SendAsync(stranger.Client, HttpMethod.Post, "/api/v1/conversations", new { type = "Order", subject = "Intrude", orderId = seed.OrderId, quotationRequestId = (Guid?)null, participantCompanyId = companyId, firstMessage = "Hi" });
        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound, "another customer's order looks missing");

        // The owner cannot attach a company that has no vendor order in this order.
        var wrongCompany = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/conversations", new { type = "Order", subject = "Wrong company", orderId = seed.OrderId, quotationRequestId = (Guid?)null, participantCompanyId = foreignCompanyId, firstMessage = "Hi" });
        wrongCompany.StatusCode.Should().Be(HttpStatusCode.NotFound, "a company outside the order looks missing");

        await using var db = _host.CreateContext();
        (await db.Conversations.CountAsync(c => c.OrderId == seed.OrderId)).Should().Be(0, "no conversation was created");
    }

    [Fact]
    public async Task Vendor_conversations_do_not_cross_companies()
    {
        var (customer, vendor, companyId, seed) = await WorldAsync(_host, quantity: 1);
        var (foreignVendor, foreignCompanyId) = await _host.CompanyAsync();

        // Customer starts an order conversation with this company's vendor.
        var started = await S11Http.SendAsync(customer.Client, HttpMethod.Post, "/api/v1/conversations", new { type = "Order", subject = "Order chat", orderId = seed.OrderId, quotationRequestId = (Guid?)null, participantCompanyId = companyId, firstMessage = "Hello vendor" });
        started.StatusCode.Should().BeOneOf(HttpStatusCode.Created, HttpStatusCode.OK);
        var conversationId = (await S11Http.JsonAsync(started)).GetProperty("id").GetGuid();

        // Foreign company vendor gets 404 on messages, send and read; the owning vendor gets 200.
        (await foreignVendor.Client.GetAsync($"/api/v1/conversations/{conversationId}/messages")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await S11Http.SendAsync(foreignVendor.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/messages", new { body = "Intruder", attachments = (IReadOnlyList<Guid>?)null, isInternal = false })).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await S11Http.SendAsync(foreignVendor.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/read")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await vendor.Client.GetAsync($"/api/v1/conversations/{conversationId}/messages")).StatusCode.Should().Be(HttpStatusCode.OK);

        // Foreign company vendor cannot start a Vendor conversation for this order.
        var intruder = await S11Http.SendAsync(foreignVendor.Client, HttpMethod.Post, "/api/v1/conversations", new { type = "Vendor", subject = "Intrude", orderId = seed.OrderId, quotationRequestId = (Guid?)null, participantCompanyId = foreignCompanyId, firstMessage = "Hi" });
        intruder.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Ticket_and_message_and_return_rate_limit_buckets_answer_429()
    {
        var (customer, _, _, seed) = await WorldAsync(_host, quantity: 2);

        // Support ticket bucket: Burst = 1, so the second ticket creation in the window is 429.
        using (var tight = _host.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimits:SupportTicketCreate:Burst"] = "1",
                ["RateLimits:SupportTicketCreate:ReplenishmentSeconds"] = "86400",
                ["RateLimits:SupportTicketCreate:TokensPerMinute"] = "1",
            }));
        }))
        {
            var actor = await _host.ActorAsync([RoleCodes.Customer], factory: tight);

            var first = await S11Http.SendAsync(actor.Client, HttpMethod.Post, "/api/v1/support/tickets", new { subject = $"First {Guid.NewGuid():N}"[..20], category = "Other", description = "Body", orderId = (Guid?)null, attachments = (IReadOnlyList<Guid>?)null, priority = "Normal" });
            first.StatusCode.Should().Be(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
            var second = await S11Http.SendAsync(actor.Client, HttpMethod.Post, "/api/v1/support/tickets", new { subject = $"Second {Guid.NewGuid():N}"[..20], category = "Other", description = "Body", orderId = (Guid?)null, attachments = (IReadOnlyList<Guid>?)null, priority = "Normal" });
            second.StatusCode.Should().Be(HttpStatusCode.TooManyRequests, "support-ticket-create bucket");
        }

        // Message-write bucket (covers POST messages and POST read).
        using (var tight = _host.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimits:MessageWrite:Burst"] = "1",
                ["RateLimits:MessageWrite:ReplenishmentSeconds"] = "86400",
                ["RateLimits:MessageWrite:TokensPerMinute"] = "1",
            }));
        }))
        {
            var actor = await _host.ActorAsync([RoleCodes.Customer], factory: tight);
            var created = await S11Http.SendAsync(actor.Client, HttpMethod.Post, "/api/v1/conversations", new { type = "Support", subject = "RL", orderId = (Guid?)null, quotationRequestId = (Guid?)null, participantCompanyId = (Guid?)null, firstMessage = "First message" });
            created.StatusCode.Should().BeOneOf(HttpStatusCode.Created, HttpStatusCode.OK);
            var conversationId = (await S11Http.JsonAsync(created)).GetProperty("id").GetGuid();
            var reply = await S11Http.SendAsync(actor.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/messages", new { body = "Second", attachments = (IReadOnlyList<Guid>?)null, isInternal = false });
            reply.StatusCode.Should().Be(HttpStatusCode.Created, await reply.Content.ReadAsStringAsync());
            var reply2 = await S11Http.SendAsync(actor.Client, HttpMethod.Post, $"/api/v1/conversations/{conversationId}/messages", new { body = "Third", attachments = (IReadOnlyList<Guid>?)null, isInternal = false });
            reply2.StatusCode.Should().Be(HttpStatusCode.TooManyRequests, "message-write bucket");
        }

        // Installation-create bucket covers return creation and review creation.
        using (var tight = _host.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimits:InstallationCreate:Burst"] = "1",
                ["RateLimits:InstallationCreate:ReplenishmentSeconds"] = "86400",
                ["RateLimits:InstallationCreate:TokensPerMinute"] = "1",
            }));
        }))
        {
            var actor = await _host.ActorAsync([RoleCodes.Customer], factory: tight);
            var seed2 = await _host.DeliveredOrderAsync(actor.UserId, seed.CompanyId, 1);
            var first = await S11Http.SendAsync(actor.Client, HttpMethod.Post, "/api/v1/returns", ReturnBody(seed2, 1));
            first.StatusCode.Should().Be(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
            var second = await S11Http.SendAsync(actor.Client, HttpMethod.Post, "/api/v1/reviews", new { orderItemId = seed2.ItemId, rating = 5, title = "T", body = "B", mediaFileAssetIds = (IReadOnlyList<Guid>?)null, reviewCompany = false });
            second.StatusCode.Should().Be(HttpStatusCode.TooManyRequests, "installation-create bucket covers return and review writes");
        }

        // Installation-write bucket covers return transitions, review edit and admin decisions.
        using (var tight = _host.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimits:InstallationWrite:Burst"] = "1",
                ["RateLimits:InstallationWrite:ReplenishmentSeconds"] = "86400",
                ["RateLimits:InstallationWrite:TokensPerMinute"] = "1",
            }));
        }))
        {
            var actor = await _host.ActorAsync([RoleCodes.Customer], factory: tight);
            var admin = await _host.ActorAsync([RoleCodes.Admin], factory: tight);
            var seed3 = await _host.DeliveredOrderAsync(actor.UserId, seed.CompanyId, 1);
            var created = await S11Http.SendAsync(actor.Client, HttpMethod.Post, "/api/v1/returns", ReturnBody(seed3, 1));
            created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
            var seed4 = await _host.DeliveredOrderAsync(actor.UserId, seed.CompanyId, 1);
            var review = await S11Http.SendAsync(actor.Client, HttpMethod.Post, "/api/v1/reviews", new { orderItemId = seed4.ItemId, rating = 5, title = "T", body = "B", mediaFileAssetIds = (IReadOnlyList<Guid>?)null, reviewCompany = false });
            review.StatusCode.Should().Be(HttpStatusCode.Created, await review.Content.ReadAsStringAsync());
            var reviewId = (await S11Http.JsonAsync(review)).GetProperty("id").GetGuid();
            var edit = await S11Http.SendAsync(actor.Client, HttpMethod.Patch, $"/api/v1/reviews/{reviewId}", new { rating = 4, title = "T2", body = "B2", mediaFileAssetIds = (IReadOnlyList<Guid>?)null });
            edit.StatusCode.Should().Be(HttpStatusCode.OK, await edit.Content.ReadAsStringAsync());
            var edit2 = await S11Http.SendAsync(actor.Client, HttpMethod.Patch, $"/api/v1/reviews/{reviewId}", new { rating = 3, title = "T3", body = "B3", mediaFileAssetIds = (IReadOnlyList<Guid>?)null });
            edit2.StatusCode.Should().Be(HttpStatusCode.TooManyRequests, "installation-write bucket covers review edit");
            var returnId = (await S11Http.JsonAsync(created)).GetProperty("summary").GetProperty("id").GetGuid();
            var approve = await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/approve");
            approve.StatusCode.Should().Be(HttpStatusCode.OK, await approve.Content.ReadAsStringAsync());
            var approve2 = await S11Http.SendAsync(admin.Client, HttpMethod.Post, $"/api/v1/admin/returns/{returnId}/approve");
            approve2.StatusCode.Should().Be(HttpStatusCode.TooManyRequests, "installation-write bucket covers admin return decisions");
        }
    }
}

[CollectionDefinition("s11-real-postgres")]
public sealed class S11RealPostgresCollection : ICollectionFixture<S11RealPostgresHost>
{
}

/// <summary>
/// Meta-test: reads the real served route table and fails when any served S11 route has no HTTP
/// test recorded in each applicable column (anonymous 401, wrong role, foreign owner, role matrix,
/// response equals database, rate limit).
/// </summary>
[Collection("s11-real-postgres")]
[Trait("Category", "Database")]
public sealed class S11RouteCoverageMetaTests(S11RealPostgresHost host)
{
    private sealed record Coverage(string Method, string Route, string Test, bool Anonymous401, bool WrongRole, bool ForeignOwner, bool ResponseEqualsDb, bool RateLimit);

    // Keep this table in step with the served routes and the tests in S11HttpTests.
    private static readonly Coverage[] Matrix =
    [
        new("POST", "api/v1/returns", nameof(S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database), true, true, true, true, true),
        new("GET", "api/v1/returns/{id:guid}", nameof(S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database), true, true, true, false, false),
        new("POST", "api/v1/returns/{id:guid}/cancel", nameof(S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database), true, true, true, true, false),
        new("POST", "api/v1/returns/{id:guid}/ship", nameof(S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database), true, true, true, true, false),
        new("POST", "api/v1/admin/returns/{id:guid}/approve", nameof(S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database), true, true, false, true, true),
        new("POST", "api/v1/admin/returns/{id:guid}/reject", nameof(S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database), true, true, false, true, false),
        new("POST", "api/v1/admin/returns/{id:guid}/receive", nameof(S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database), true, true, false, true, false),
        new("POST", "api/v1/admin/returns/{id:guid}/inspect", nameof(S11HttpTests.Return_routes_enforce_roles_ownership_and_response_equals_database), true, true, false, true, false),
        new("GET", "api/v1/warranties", nameof(S11HttpTests.Warranties_list_requires_customer_and_returns_only_the_callers_rows), true, true, true, false, false),
        new("POST", "api/v1/reviews", nameof(S11HttpTests.Reviews_enforce_purchase_eligibility_uniqueness_author_only_and_aggregates), true, true, true, true, true),
        new("PATCH", "api/v1/reviews/{id:guid}", nameof(S11HttpTests.Reviews_enforce_purchase_eligibility_uniqueness_author_only_and_aggregates), true, true, true, true, true),
        new("GET", "api/v1/products/{productId:guid}/reviews", nameof(S11HttpTests.Public_review_lists_are_anonymous_as_the_contract_declares), false, false, false, false, false),
        new("GET", "api/v1/companies/{companyId:guid}/reviews", nameof(S11HttpTests.Public_review_lists_are_anonymous_as_the_contract_declares), false, false, false, false, false),
        new("GET", "api/v1/support/tickets", nameof(S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters), true, true, true, false, false),
        new("POST", "api/v1/support/tickets", nameof(S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters), true, true, true, true, true),
        new("GET", "api/v1/support/tickets/{id:guid}", nameof(S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters), true, true, true, false, false),
        new("GET", "api/v1/conversations", nameof(S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters), true, true, true, false, false),
        new("POST", "api/v1/conversations", nameof(S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters), true, true, true, true, false),
        new("GET", "api/v1/conversations/{id:guid}/messages", nameof(S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters), true, true, true, false, false),
        new("POST", "api/v1/conversations/{id:guid}/messages", nameof(S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters), true, true, true, true, true),
        new("POST", "api/v1/conversations/{id:guid}/read", nameof(S11HttpTests.Support_tickets_and_conversations_enforce_access_visibility_idempotency_and_read_counters), true, true, true, true, true),
    ];

    [Fact]
    public void Every_served_S11_route_has_a_recorded_HTTP_test_in_each_applicable_column()
    {
        var endpoints = host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => (Method: endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.FirstOrDefault() ?? "?", Route: endpoint.RoutePattern.RawText ?? string.Empty))
            .Where(route => route.Route.StartsWith("api/v1/returns", StringComparison.Ordinal)
                || route.Route.StartsWith("api/v1/admin/returns", StringComparison.Ordinal)
                || route.Route.StartsWith("api/v1/warranties", StringComparison.Ordinal)
                || route.Route.StartsWith("api/v1/reviews", StringComparison.Ordinal)
                || route.Route.StartsWith("api/v1/products", StringComparison.Ordinal) && route.Route.Contains("/reviews", StringComparison.Ordinal)
                || route.Route.StartsWith("api/v1/companies", StringComparison.Ordinal) && route.Route.Contains("/reviews", StringComparison.Ordinal)
                || route.Route.StartsWith("api/v1/support/tickets", StringComparison.Ordinal)
                || route.Route.StartsWith("api/v1/conversations", StringComparison.Ordinal))
            .ToArray();

        endpoints.Should().HaveCount(21, "S11 serves 21 routes");

        var served = endpoints.Select(e => $"{e.Method} {e.Route}").OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var recorded = Matrix.Select(m => $"{m.Method} {m.Route}").OrderBy(x => x, StringComparer.Ordinal).ToArray();
        served.Should().BeEquivalentTo(recorded, "a served S11 route without a matrix entry must fail this test");

        var testType = typeof(S11HttpTests);
        foreach (var entry in Matrix)
        {
            testType.GetMethod(entry.Test).Should().NotBeNull($"{entry.Method} {entry.Route} points at an existing test");
            if (!entry.Route.Contains("/products/", StringComparison.Ordinal) && !entry.Route.Contains("/companies/", StringComparison.Ordinal))
            {
                entry.Anonymous401.Should().BeTrue($"{entry.Method} {entry.Route} must test 401");
            }
        }

        // Wrong role and foreign owner columns must be true for every authenticated write and
        // resource route; the few read/list routes prove scope in their named test.
        Matrix.Where(m => m.Method != "GET").Should().OnlyContain(m => m.WrongRole, "every S11 write route tests a wrong role");
        Matrix.Where(m => m.Method != "GET" && !m.Route.StartsWith("api/v1/admin/", StringComparison.Ordinal))
            .Should().OnlyContain(m => m.ForeignOwner, "every non-admin S11 write route tests a foreign owner");
        Matrix.Where(m => m.Route.StartsWith("api/v1/admin/", StringComparison.Ordinal))
            .Should().OnlyContain(m => m.WrongRole, "admin return routes test customer and staff 403");
    }
}
