using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Infrastructure.Persistence.Stores;

public sealed class AfterSalesStore(SouqSmartDbContext db) : IAfterSalesStore
{
    public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken) => BeginAsync(cancellationToken);
    public async Task<DateTimeOffset> GetTransactionNowAsync(CancellationToken cancellationToken) =>
        await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT now() AS \"Value\"").SingleAsync(cancellationToken);

    private async Task<ITransactionScope> BeginAsync(CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        return new Scope(transaction);
    }

    private sealed class Scope(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction) : ITransactionScope
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new BusinessRuleException(ErrorCodes.ConcurrencyConflict); }
    }

    public Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken) { db.AuditLogs.Add(audit); return Task.CompletedTask; }
    public Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken) { db.Notifications.Add(notification); return Task.CompletedTask; }

    public async Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken)
    {
        if (sequence is not ("return_numbers" or "support_ticket_numbers"))
            throw new ArgumentOutOfRangeException(nameof(sequence), sequence, "unknown sequence");
        return await db.Database.SqlQuery<long>($"SELECT nextval({sequence}) AS \"Value\"").SingleAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ListAdminUserIdsAsync(CancellationToken cancellationToken) =>
        await (from userRole in db.UserRoles.AsNoTracking()
               join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
               join user in db.UserAccounts.AsNoTracking() on userRole.UserId equals user.Id
               where (role.Code == RoleCodes.Admin || role.Code == RoleCodes.SuperAdmin || role.Code == RoleCodes.Staff) && user.IsActive
               select userRole.UserId).Distinct().ToListAsync(cancellationToken);

    public Task<Order?> FindOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
        db.Orders.AsNoTracking().FirstOrDefaultAsync(row => row.Id == orderId, cancellationToken);

    public async Task<IReadOnlyList<OrderItem>> ListOrderItemsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.OrderItems.AsNoTracking().Where(row => ids.Contains(row.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<VendorOrder>> ListVendorOrdersAsync(Guid orderId, CancellationToken cancellationToken) =>
        await db.VendorOrders.AsNoTracking().Where(row => row.OrderId == orderId).ToListAsync(cancellationToken);

    public Task<OrderItem?> LockOrderItemAsync(Guid orderItemId, CancellationToken cancellationToken) =>
        db.OrderItems.FromSqlInterpolated($"SELECT *, xmin FROM order_items WHERE id = {orderItemId} FOR UPDATE")
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<int> SumReturnedQuantityAsync(Guid orderItemId, CancellationToken cancellationToken) =>
        await (from item in db.ReturnItems.AsNoTracking()
               join request in db.ReturnRequests.AsNoTracking() on item.ReturnRequestId equals request.Id
               where item.OrderItemId == orderItemId
                     && request.Status != ReturnRequestStatus.Cancelled
                     && request.Status != ReturnRequestStatus.Rejected
               select item.Quantity).SumAsync(cancellationToken);

    public async Task<Guid?> FindCustomerProfileIdAsync(Guid customerUserId, CancellationToken cancellationToken) =>
        await db.CustomerProfiles.AsNoTracking().Where(p => p.UserId == customerUserId).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(cancellationToken);

    public async Task<Address?> FindOwnedAddressAsync(Guid customerUserId, Guid addressId, CancellationToken cancellationToken)
    {
        var profileId = await FindCustomerProfileIdAsync(customerUserId, cancellationToken);
        if (profileId is null) return null;
        return await db.Addresses.AsNoTracking().FirstOrDefaultAsync(
            a => a.Id == addressId && a.CustomerProfileId == profileId && a.ArchivedAt == null, cancellationToken);
    }

    public Task<bool> UserBelongsToCompanyAsync(Guid userId, Guid companyId, CancellationToken cancellationToken) =>
        db.CompanyMemberships.AsNoTracking().AnyAsync(
            m => m.CompanyId == companyId && m.UserAccountId == userId && m.Status == CompanyMembershipStatus.Active, cancellationToken);

    public async Task<Guid?> FindCompanyOwnerUserIdAsync(Guid companyId, CancellationToken cancellationToken) =>
        await db.CompanyMemberships.AsNoTracking()
            .Where(m => m.CompanyId == companyId && m.Status == CompanyMembershipStatus.Active)
            .OrderBy(m => m.Role == CompanyMembershipRole.Owner ? 0 : 1)
            .ThenBy(m => m.CreatedAt)
            .Select(m => (Guid?)m.UserAccountId)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<Product?> FindProductAsync(Guid productId, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId, cancellationToken);

    public Task<Company?> FindCompanyAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken);

    public async Task<IReadOnlyList<Product>> ListProductsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Company>> ListCompaniesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Companies.AsNoTracking().Where(c => ids.Contains(c.Id)).ToListAsync(cancellationToken);

    public Task AddReturnAsync(ReturnRequest request, CancellationToken cancellationToken) { db.ReturnRequests.Add(request); return Task.CompletedTask; }
    public Task AddReturnItemAsync(ReturnItem item, CancellationToken cancellationToken) { db.ReturnItems.Add(item); return Task.CompletedTask; }
    public Task<ReturnRequest?> FindReturnAsync(Guid id, CancellationToken cancellationToken) => db.ReturnRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ReturnItem>> ListReturnItemsAsync(Guid returnRequestId, CancellationToken cancellationToken) =>
        await db.ReturnItems.AsNoTracking().Where(i => i.ReturnRequestId == returnRequestId).OrderBy(i => i.CreatedAt).ThenBy(i => i.Id).ToListAsync(cancellationToken);

    public async Task<bool> TransitionReturnAsync(Guid id, string expectedStatus, string targetStatus, DateTimeOffset now, decimal? refundAmount, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<ReturnRequestStatus>(expectedStatus, true, out var expected) || !Enum.IsDefined(expected)
            || !Enum.TryParse<ReturnRequestStatus>(targetStatus, true, out var target) || !Enum.IsDefined(target))
            throw new BusinessRuleException(ErrorCodes.ValidationError);

        var affected = await db.ReturnRequests
            .Where(r => r.Id == id && r.Status == expected)
            .ExecuteUpdateAsync(setters =>
            {
                setters.SetProperty(r => r.Status, target);
                setters.SetProperty(r => r.UpdatedAt, now);
                if (target == ReturnRequestStatus.Approved) setters.SetProperty(r => r.ApprovedAt, now);
                if (target == ReturnRequestStatus.Received) setters.SetProperty(r => r.ReceivedAt, now);
                if (target is ReturnRequestStatus.Refunded or ReturnRequestStatus.Closed or ReturnRequestStatus.Rejected or ReturnRequestStatus.Cancelled)
                    setters.SetProperty(r => r.ResolvedAt, now);
                if (refundAmount is not null && target == ReturnRequestStatus.RefundPending)
                    setters.SetProperty(r => r.RefundAmount, refundAmount.Value);
            }, cancellationToken);
        return affected == 1;
    }

    public async Task<IReadOnlyList<AuditLog>> ListAuditAsync(string entityType, Guid entityId, int take, CancellationToken cancellationToken)
    {
        var id = entityId.ToString();
        return await db.AuditLogs.AsNoTracking().Where(a => a.EntityType == entityType && a.EntityId == id)
            .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).Take(take).ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<Warranty> Items, int TotalCount)> ListWarrantiesAsync(
        Guid customerUserId, IReadOnlyCollection<string> statuses, Guid? productId, string sort, int pageIndex, int pageSize, CancellationToken cancellationToken)
    {
        var query = from warranty in db.Warranties.AsNoTracking()
                    join item in db.OrderItems.AsNoTracking() on warranty.OrderItemId equals item.Id
                    join order in db.Orders.AsNoTracking() on item.OrderId equals order.Id
                    where order.CustomerUserId == customerUserId
                    select warranty;
        if (statuses.Count > 0)
        {
            var parsed = statuses.Select(s => Enum.TryParse<WarrantyStatus>(s, true, out var v) && Enum.IsDefined(v) ? v : throw new BusinessRuleException(ErrorCodes.InvalidFilter)).ToArray();
            query = query.Where(w => parsed.Contains(w.Status));
        }
        if (productId is { } pid)
        {
            query = from warranty in query
                    join item in db.OrderItems.AsNoTracking() on warranty.OrderItemId equals item.Id
                    where item.ProductId == pid
                    select warranty;
        }
        var total = await query.CountAsync(cancellationToken);
        var desc = sort.StartsWith("-", StringComparison.Ordinal);
        var field = desc ? sort[1..] : sort;
        if (field is not ("endsAt" or "startsAt")) throw new BusinessRuleException(ErrorCodes.InvalidSort);
        var ordered = field == "startsAt"
            ? (desc ? query.OrderByDescending(w => w.StartDate).ThenByDescending(w => w.Id) : query.OrderBy(w => w.StartDate).ThenBy(w => w.Id))
            : (desc ? query.OrderByDescending(w => w.EndDate).ThenByDescending(w => w.Id) : query.OrderBy(w => w.EndDate).ThenBy(w => w.Id));
        var rows = await ordered.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (rows, total);
    }

    public Task AddReviewAsync(Review review, CancellationToken cancellationToken) { db.Reviews.Add(review); return Task.CompletedTask; }
    public Task<Review?> FindReviewAsync(Guid id, CancellationToken cancellationToken) => db.Reviews.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    public Task<Review?> FindReviewByOrderItemAsync(Guid orderItemId, CancellationToken cancellationToken) =>
        db.Reviews.AsNoTracking().FirstOrDefaultAsync(r => r.OrderItemId == orderItemId, cancellationToken);

    public Task RecomputeProductRatingAsync(Guid productId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE products SET rating_average = COALESCE((SELECT ROUND(AVG(rating)::numeric, 2) FROM reviews WHERE product_id = {productId} AND status = 'Published'), 0),
                                 rating_count = (SELECT COUNT(*) FROM reviews WHERE product_id = {productId} AND status = 'Published')
             WHERE id = {productId}
             """, cancellationToken);

    public Task RecomputeCompanyRatingAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE companies SET rating_average = COALESCE((SELECT ROUND(AVG(rating)::numeric, 2) FROM reviews WHERE company_id = {companyId} AND status = 'Published'), 0),
                                  rating_count = (SELECT COUNT(*) FROM reviews WHERE company_id = {companyId} AND status = 'Published')
             WHERE id = {companyId}
             """, cancellationToken);

    public Task<Refund?> FindRefundAsync(Guid id, CancellationToken cancellationToken) =>
        db.Refunds.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> ListOrderNumbersByItemAsync(IReadOnlyCollection<Guid> orderItemIds, CancellationToken cancellationToken)
    {
        var ids = orderItemIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0) return new Dictionary<Guid, string>();
        return await (from item in db.OrderItems.AsNoTracking()
                      join order in db.Orders.AsNoTracking() on item.OrderId equals order.Id
                      where ids.Contains(item.Id)
                      select new { item.Id, order.OrderNumber })
            .ToDictionaryAsync(x => x.Id, x => x.OrderNumber, cancellationToken);
    }

    private IQueryable<Review> PublishedReviewQuery(bool forCompany, Guid targetId) =>
        forCompany
            ? db.Reviews.AsNoTracking().Where(r => r.Status == ReviewStatus.Published && r.CompanyId == targetId)
            : db.Reviews.AsNoTracking().Where(r => r.Status == ReviewStatus.Published && r.ProductId == targetId);

    public async Task<ReviewRatingSummary> GetReviewSummaryAsync(bool forCompany, Guid targetId, CancellationToken cancellationToken)
    {
        var grouped = await PublishedReviewQuery(forCompany, targetId)
            .GroupBy(r => r.Rating)
            .Select(g => new { Rating = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var count = grouped.Sum(g => g.Count);
        var average = count == 0
            ? 0m
            : Math.Round(grouped.Sum(g => (decimal)g.Rating * g.Count) / count, 2, MidpointRounding.AwayFromZero);
        int At(int rating) => grouped.Where(g => g.Rating == rating).Sum(g => g.Count);
        return new ReviewRatingSummary(count, average, At(1), At(2), At(3), At(4), At(5));
    }

    /// <summary>
    /// Published-only keyset pagination. Ordering is total: (PublishedAt, Id) for the newest sort and
    /// (Rating, PublishedAt, Id) for the rating sorts, so a page boundary is stable and no row repeats or skips.
    /// </summary>
    private async Task<(IReadOnlyList<Review> Items, bool HasMore)> ListReviewsAsync(
        bool forCompany, Guid targetId, int? rating, string sort, ReviewCursorPosition? position, int limit, bool withMedia, CancellationToken cancellationToken)
    {
        var query = PublishedReviewQuery(forCompany, targetId);
        if (rating is { } wanted) query = query.Where(r => r.Rating == wanted);
        if (withMedia) query = query.Where(r => r.MediaFileIds != "[]");
        if (position is { } anchor)
        {
            var anchorPublished = anchor.PublishedAt;
            var anchorId = anchor.Id;
            var anchorRating = anchor.Rating;
            query = sort switch
            {
                "rating_desc" => query.Where(r => r.Rating < anchorRating
                    || (r.Rating == anchorRating && ((r.PublishedAt ?? r.CreatedAt) < anchorPublished
                        || ((r.PublishedAt ?? r.CreatedAt) == anchorPublished && r.Id.CompareTo(anchorId) < 0)))),
                "rating_asc" => query.Where(r => r.Rating > anchorRating
                    || (r.Rating == anchorRating && ((r.PublishedAt ?? r.CreatedAt) < anchorPublished
                        || ((r.PublishedAt ?? r.CreatedAt) == anchorPublished && r.Id.CompareTo(anchorId) < 0)))),
                _ => query.Where(r => (r.PublishedAt ?? r.CreatedAt) < anchorPublished
                    || ((r.PublishedAt ?? r.CreatedAt) == anchorPublished && r.Id.CompareTo(anchorId) < 0)),
            };
        }

        var ordered = sort switch
        {
            "rating_desc" => query.OrderByDescending(r => r.Rating).ThenByDescending(r => r.PublishedAt ?? r.CreatedAt).ThenByDescending(r => r.Id),
            "rating_asc" => query.OrderBy(r => r.Rating).ThenByDescending(r => r.PublishedAt ?? r.CreatedAt).ThenByDescending(r => r.Id),
            _ => query.OrderByDescending(r => r.PublishedAt ?? r.CreatedAt).ThenByDescending(r => r.Id),
        };
        var rows = await ordered.Take(limit + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > limit;
        if (hasMore) rows.RemoveAt(rows.Count - 1);
        return (rows, hasMore);
    }

    public Task<(IReadOnlyList<Review> Items, bool HasMore)> ListProductReviewsAsync(
        Guid productId, int? rating, string sort, ReviewCursorPosition? position, int limit, bool withMedia, CancellationToken cancellationToken) =>
        ListReviewsAsync(false, productId, rating, sort, position, limit, withMedia, cancellationToken);

    public Task<(IReadOnlyList<Review> Items, bool HasMore)> ListCompanyReviewsAsync(
        Guid companyId, int? rating, string sort, ReviewCursorPosition? position, int limit, CancellationToken cancellationToken) =>
        ListReviewsAsync(true, companyId, rating, sort, position, limit, false, cancellationToken);

    public async Task<(IReadOnlyList<Review> Items, int TotalCount)> ListCustomerReviewsAsync(Guid customerUserId, int pageIndex, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Reviews.AsNoTracking().Where(r => r.CustomerUserId == customerUserId);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (rows, total);
    }

    public Task AddTicketAsync(SupportTicket ticket, CancellationToken cancellationToken) { db.SupportTickets.Add(ticket); return Task.CompletedTask; }
    public Task<SupportTicket?> FindTicketAsync(Guid id, CancellationToken cancellationToken) => db.SupportTickets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    public Task<SupportTicket?> LockTicketAsync(Guid id, CancellationToken cancellationToken) =>
        db.SupportTickets.FromSqlInterpolated($"SELECT * FROM support_tickets WHERE id = {id} FOR UPDATE").FirstOrDefaultAsync(cancellationToken);

    public Task<SupportTicket?> FindDuplicateOpenTicketAsync(Guid customerUserId, string subject, DateTimeOffset since, CancellationToken cancellationToken) =>
        db.SupportTickets.AsNoTracking().Where(t => t.CustomerUserId == customerUserId && t.Subject == subject
                && t.CreatedAt >= since && t.Status != SupportTicketStatus.Closed && t.Status != SupportTicketStatus.Resolved)
            .OrderByDescending(t => t.CreatedAt).FirstOrDefaultAsync(cancellationToken);

    public async Task AcquireDuplicateTicketLockAsync(Guid customerUserId, string subject, CancellationToken cancellationToken)
    {
        var key = $"support:{customerUserId}:{subject}";
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
    }

    public Task<Conversation?> FindConversationForTicketAsync(Guid ticketId, CancellationToken cancellationToken) =>
        db.Conversations.AsNoTracking().FirstOrDefaultAsync(c => c.SupportTicketId == ticketId, cancellationToken);

    public async Task<(IReadOnlyList<SupportTicket> Items, int TotalCount)> ListTicketsAsync(
        Guid? customerUserId, IReadOnlyCollection<string> statuses, IReadOnlyCollection<string> categories,
        DateTimeOffset? createdFrom, DateTimeOffset? createdTo, string sort, int pageIndex, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.SupportTickets.AsNoTracking().AsQueryable();
        if (customerUserId is { } cid) query = query.Where(t => t.CustomerUserId == cid);
        if (statuses.Count > 0)
        {
            var parsed = statuses.Select(s => Enum.TryParse<SupportTicketStatus>(s, true, out var v) && Enum.IsDefined(v) ? v : throw new BusinessRuleException(ErrorCodes.InvalidFilter)).ToArray();
            query = query.Where(t => parsed.Contains(t.Status));
        }
        if (categories.Count > 0)
        {
            var parsed = categories.Select(s => Enum.TryParse<TicketCategory>(s, true, out var v) && Enum.IsDefined(v) ? v : throw new BusinessRuleException(ErrorCodes.InvalidFilter)).ToArray();
            query = query.Where(t => parsed.Contains(t.Category));
        }
        if (createdFrom is { } from) query = query.Where(t => t.CreatedAt >= from);
        if (createdTo is { } to) query = query.Where(t => t.CreatedAt <= to);
        var total = await query.CountAsync(cancellationToken);
        var desc = sort.StartsWith("-", StringComparison.Ordinal);
        var field = desc ? sort[1..] : sort;
        if (field is not ("lastMessageAt" or "createdAt" or "status")) throw new BusinessRuleException(ErrorCodes.InvalidSort);
        var ordered = field switch
        {
            "createdAt" => desc ? query.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id) : query.OrderBy(t => t.CreatedAt).ThenBy(t => t.Id),
            "status" => desc ? query.OrderByDescending(t => t.Status).ThenByDescending(t => t.Id) : query.OrderBy(t => t.Status).ThenBy(t => t.Id),
            _ => desc ? query.OrderByDescending(t => t.LastMessageAt).ThenByDescending(t => t.Id) : query.OrderBy(t => t.LastMessageAt).ThenBy(t => t.Id),
        };
        var rows = await ordered.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (rows, total);
    }

    public Task AddConversationAsync(Conversation conversation, CancellationToken cancellationToken) { db.Conversations.Add(conversation); return Task.CompletedTask; }
    public Task<Conversation?> FindConversationAsync(Guid id, CancellationToken cancellationToken) => db.Conversations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    public Task<Conversation?> LockConversationAsync(Guid id, CancellationToken cancellationToken) =>
        db.Conversations.FromSqlInterpolated($"SELECT * FROM conversations WHERE id = {id} FOR UPDATE").FirstOrDefaultAsync(cancellationToken);

    public Task<Conversation?> FindOpenContextConversationAsync(Guid customerUserId, string type, Guid? orderId, Guid? quotationRequestId, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<ConversationType>(type, true, out var parsed) || !Enum.IsDefined(parsed)) return Task.FromResult<Conversation?>(null);
        return db.Conversations.AsNoTracking()
            .Where(c => c.CustomerUserId == customerUserId && c.Type == parsed && c.Status == ConversationStatus.Active
                        && c.OrderId == orderId && c.QuotationRequestId == quotationRequestId)
            .OrderByDescending(c => c.CreatedAt).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<Conversation> Items, int TotalCount)> ListConversationsAsync(
        Guid? customerUserId, Guid? counterpartyUserId, IReadOnlyCollection<Guid>? companyIds, IReadOnlyCollection<string> types,
        bool unreadOnly, string sort, int pageIndex, int pageSize, bool unreadForCustomer, CancellationToken cancellationToken)
    {
        var query = db.Conversations.AsNoTracking().AsQueryable();
        if (customerUserId is not null || counterpartyUserId is not null || companyIds is not null)
        {
            var cid = customerUserId;
            var uid = counterpartyUserId;
            var companies = companyIds?.ToArray() ?? [];
            query = query.Where(c => (cid != null && c.CustomerUserId == cid)
                || (uid != null && (c.CounterpartyUserId == uid || c.CustomerUserId == uid))
                || (companies.Length > 0 && c.CounterpartyCompanyId != null && companies.Contains(c.CounterpartyCompanyId.Value))
                || (uid != null && c.CustomerUserId == uid));
        }
        if (types.Count > 0)
        {
            var parsed = types.Select(s => Enum.TryParse<ConversationType>(s, true, out var v) && Enum.IsDefined(v) ? v : throw new BusinessRuleException(ErrorCodes.InvalidFilter)).ToArray();
            query = query.Where(c => parsed.Contains(c.Type));
        }
        if (unreadOnly)
        {
            query = unreadForCustomer
                ? query.Where(c => c.CustomerUnreadCount > 0 || c.CounterpartyUnreadCount > 0 || c.StaffUnreadCount > 0)
                : query.Where(c => c.CustomerUnreadCount > 0 || c.CounterpartyUnreadCount > 0 || c.StaffUnreadCount > 0);
        }
        var total = await query.CountAsync(cancellationToken);
        var desc = sort.StartsWith("-", StringComparison.Ordinal);
        var field = desc ? sort[1..] : sort;
        if (field is not ("lastMessageAt" or "createdAt")) throw new BusinessRuleException(ErrorCodes.InvalidSort);
        var ordered = field == "createdAt"
            ? (desc ? query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id) : query.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id))
            : (desc ? query.OrderByDescending(c => c.LastMessageAt).ThenByDescending(c => c.Id) : query.OrderBy(c => c.LastMessageAt).ThenBy(c => c.Id));
        var rows = await ordered.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (rows, total);
    }

    public async Task<IReadOnlyDictionary<Guid, int>> ListUnreadCountsAsync(IReadOnlyCollection<Guid> ids, Guid viewerUserId, bool isStaff, CancellationToken cancellationToken)
    {
        var rows = await db.Conversations.AsNoTracking().Where(c => ids.Contains(c.Id))
            .Select(c => new { c.Id, c.CustomerUserId, c.CounterpartyUserId, c.CustomerUnreadCount, c.CounterpartyUnreadCount, c.StaffUnreadCount })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.Id, r =>
            r.CustomerUserId == viewerUserId ? r.CustomerUnreadCount
            : isStaff ? r.StaffUnreadCount
            : r.CounterpartyUnreadCount);
    }

    public Task AddMessageAsync(Message message, CancellationToken cancellationToken) { db.Messages.Add(message); return Task.CompletedTask; }
    public Task<Message?> FindMessageByClientKeyAsync(Guid conversationId, Guid senderUserId, string clientKey, CancellationToken cancellationToken) =>
        db.Messages.AsNoTracking().FirstOrDefaultAsync(m => m.ConversationId == conversationId && m.SenderUserId == senderUserId && m.ClientKey == clientKey);

    public Task<bool> HasRecentDuplicateMessageAsync(Guid conversationId, Guid senderUserId, string body, DateTimeOffset since, CancellationToken cancellationToken) =>
        db.Messages.AsNoTracking().AnyAsync(m => m.ConversationId == conversationId && m.SenderUserId == senderUserId && m.Body == body && m.CreatedAt >= since, cancellationToken);

    public async Task<(IReadOnlyList<Message> Items, int TotalCount)> ListMessagesAsync(
        Guid conversationId, Guid? cursor, bool newestFirst, int limit, bool includeInternal, CancellationToken cancellationToken)
    {
        var query = db.Messages.AsNoTracking().Where(m => m.ConversationId == conversationId);
        if (!includeInternal) query = query.Where(m => !m.IsInternal);
        var total = await query.CountAsync(cancellationToken);
        if (cursor is { } cursorId)
        {
            var anchor = await db.Messages.AsNoTracking().Where(m => m.Id == cursorId)
                .Select(m => new { m.CreatedAt, m.Id }).FirstOrDefaultAsync(cancellationToken);
            if (anchor is null) throw new BusinessRuleException(ErrorCodes.InvalidCursor);
            query = newestFirst
                ? query.Where(m => m.CreatedAt < anchor.CreatedAt || (m.CreatedAt == anchor.CreatedAt && m.Id.CompareTo(anchor.Id) < 0))
                : query.Where(m => m.CreatedAt > anchor.CreatedAt || (m.CreatedAt == anchor.CreatedAt && m.Id.CompareTo(anchor.Id) > 0));
        }
        var rows = newestFirst
            ? await query.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).Take(limit).ToListAsync(cancellationToken)
            : await query.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id).Take(limit).ToListAsync(cancellationToken);
        return (rows, total);
    }

    public async Task<IReadOnlyList<UserAccount>> ListUsersAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.UserAccounts.AsNoTracking().Where(u => ids.Contains(u.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> ListRoleCodesAsync(Guid userId, CancellationToken cancellationToken) =>
        await (from ur in db.UserRoles.AsNoTracking()
               join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
               where ur.UserId == userId
               select r.Code).ToListAsync(cancellationToken);

    public Task<QuotationRequest?> FindQuotationRequestAsync(Guid id, CancellationToken cancellationToken) =>
        db.QuotationRequests.AsNoTracking().FirstOrDefaultAsync(q => q.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListQuotationRecipientCompaniesAsync(Guid quotationRequestId, CancellationToken cancellationToken) =>
        await db.QuotationRecipients.AsNoTracking().Where(r => r.QuotationRequestId == quotationRequestId)
            .Select(r => r.CompanyId).Distinct().ToListAsync(cancellationToken);
}
