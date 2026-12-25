using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Common.Abstractions;

public interface IAfterSalesSettings
{
    int ReturnWindowDays { get; }
    int ReviewEditWindowDays { get; }
    int DuplicateTicketWindowSeconds { get; }
    int DuplicateMessageWindowSeconds { get; }
}

/// <summary>Ordering position of a review cursor. PublishedAt is the effective publish time (PublishedAt ?? CreatedAt).</summary>
public sealed record ReviewCursorPosition(string Sort, int Rating, DateTimeOffset PublishedAt, Guid Id);

/// <summary>Published-only rating summary of a product or company.</summary>
public sealed record ReviewRatingSummary(int Count, decimal Average, int One, int Two, int Three, int Four, int Five);

public interface IAfterSalesStore
{
    Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken);
    Task<DateTimeOffset> GetTransactionNowAsync(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken);
    Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken);
    Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> ListAdminUserIdsAsync(CancellationToken cancellationToken);

    Task<Order?> FindOrderAsync(Guid orderId, CancellationToken cancellationToken);
    Task<IReadOnlyList<OrderItem>> ListOrderItemsAsync(IReadOnlyCollection<Guid> orderItemIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<VendorOrder>> ListVendorOrdersAsync(Guid orderId, CancellationToken cancellationToken);
    Task<OrderItem?> LockOrderItemAsync(Guid orderItemId, CancellationToken cancellationToken);
    Task<int> SumReturnedQuantityAsync(Guid orderItemId, CancellationToken cancellationToken);
    Task<Guid?> FindCustomerProfileIdAsync(Guid customerUserId, CancellationToken cancellationToken);
    Task<Address?> FindOwnedAddressAsync(Guid customerUserId, Guid addressId, CancellationToken cancellationToken);
    Task<bool> UserBelongsToCompanyAsync(Guid userId, Guid companyId, CancellationToken cancellationToken);
    Task<Guid?> FindCompanyOwnerUserIdAsync(Guid companyId, CancellationToken cancellationToken);
    Task<Product?> FindProductAsync(Guid productId, CancellationToken cancellationToken);
    Task<Company?> FindCompanyAsync(Guid companyId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Product>> ListProductsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<Company>> ListCompaniesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task AddReturnAsync(ReturnRequest request, CancellationToken cancellationToken);
    Task AddReturnItemAsync(ReturnItem item, CancellationToken cancellationToken);
    Task<ReturnRequest?> FindReturnAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReturnItem>> ListReturnItemsAsync(Guid returnRequestId, CancellationToken cancellationToken);
    Task<bool> TransitionReturnAsync(Guid id, string expectedStatus, string targetStatus, DateTimeOffset now, decimal? refundAmount, CancellationToken cancellationToken);
    Task<IReadOnlyList<AuditLog>> ListAuditAsync(string entityType, Guid entityId, int take, CancellationToken cancellationToken);

    Task<(IReadOnlyList<Warranty> Items, int TotalCount)> ListWarrantiesAsync(
        Guid customerUserId,
        IReadOnlyCollection<string> statuses,
        Guid? productId,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);

    Task AddReviewAsync(Review review, CancellationToken cancellationToken);
    Task<Review?> FindReviewAsync(Guid id, CancellationToken cancellationToken);
    Task<Review?> FindReviewByOrderItemAsync(Guid orderItemId, CancellationToken cancellationToken);
    Task RecomputeProductRatingAsync(Guid productId, CancellationToken cancellationToken);
    Task RecomputeCompanyRatingAsync(Guid companyId, CancellationToken cancellationToken);
    Task<(IReadOnlyList<Review> Items, bool HasMore)> ListProductReviewsAsync(Guid productId, int? rating, string sort, ReviewCursorPosition? position, int limit, bool withMedia, CancellationToken cancellationToken);
    Task<(IReadOnlyList<Review> Items, bool HasMore)> ListCompanyReviewsAsync(Guid companyId, int? rating, string sort, ReviewCursorPosition? position, int limit, CancellationToken cancellationToken);
    Task<ReviewRatingSummary> GetReviewSummaryAsync(bool forCompany, Guid targetId, CancellationToken cancellationToken);
    Task<(IReadOnlyList<Review> Items, int TotalCount)> ListCustomerReviewsAsync(Guid customerUserId, int pageIndex, int pageSize, CancellationToken cancellationToken);
    Task<Refund?> FindRefundAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, string>> ListOrderNumbersByItemAsync(IReadOnlyCollection<Guid> orderItemIds, CancellationToken cancellationToken);

    Task AddTicketAsync(SupportTicket ticket, CancellationToken cancellationToken);
    Task<SupportTicket?> FindTicketAsync(Guid id, CancellationToken cancellationToken);
    Task<SupportTicket?> LockTicketAsync(Guid id, CancellationToken cancellationToken);
    Task<SupportTicket?> FindDuplicateOpenTicketAsync(Guid customerUserId, string subject, DateTimeOffset since, CancellationToken cancellationToken);
    Task AcquireDuplicateTicketLockAsync(Guid customerUserId, string subject, CancellationToken cancellationToken);
    Task<Conversation?> FindConversationForTicketAsync(Guid ticketId, CancellationToken cancellationToken);
    Task<(IReadOnlyList<SupportTicket> Items, int TotalCount)> ListTicketsAsync(
        Guid? customerUserId,
        IReadOnlyCollection<string> statuses,
        IReadOnlyCollection<string> categories,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);

    Task AddConversationAsync(Conversation conversation, CancellationToken cancellationToken);
    Task<Conversation?> FindConversationAsync(Guid id, CancellationToken cancellationToken);
    Task<Conversation?> LockConversationAsync(Guid id, CancellationToken cancellationToken);
    Task<Conversation?> FindOpenContextConversationAsync(Guid customerUserId, string type, Guid? orderId, Guid? quotationRequestId, CancellationToken cancellationToken);
    Task<(IReadOnlyList<Conversation> Items, int TotalCount)> ListConversationsAsync(
        Guid? customerUserId,
        Guid? counterpartyUserId,
        IReadOnlyCollection<Guid>? companyIds,
        IReadOnlyCollection<string> types,
        bool unreadOnly,
        string sort,
        int pageIndex,
        int pageSize,
        bool unreadForCustomer,
        CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, int>> ListUnreadCountsAsync(IReadOnlyCollection<Guid> conversationIds, Guid viewerUserId, bool isStaff, CancellationToken cancellationToken);

    Task AddMessageAsync(Message message, CancellationToken cancellationToken);
    Task<Message?> FindMessageByClientKeyAsync(Guid conversationId, Guid senderUserId, string clientKey, CancellationToken cancellationToken);
    Task<bool> HasRecentDuplicateMessageAsync(Guid conversationId, Guid senderUserId, string body, DateTimeOffset since, CancellationToken cancellationToken);
    Task<(IReadOnlyList<Message> Items, int TotalCount)> ListMessagesAsync(
        Guid conversationId,
        Guid? cursor,
        bool newestFirst,
        int limit,
        bool includeInternal,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<UserAccount>> ListUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> ListRoleCodesAsync(Guid userId, CancellationToken cancellationToken);
    Task<QuotationRequest?> FindQuotationRequestAsync(Guid quotationRequestId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> ListQuotationRecipientCompaniesAsync(Guid quotationRequestId, CancellationToken cancellationToken);
}
