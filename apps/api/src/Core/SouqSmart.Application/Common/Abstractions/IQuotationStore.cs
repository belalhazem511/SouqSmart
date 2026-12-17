using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>A customer list row with the counts the summary DTO needs.</summary>
public sealed record QuotationRequestListItem(
    QuotationRequest Request,
    int RoomCount,
    int ItemCount,
    int OfferCount);

/// <summary>A vendor list row: the assigned request and this company's latest offer.</summary>
public sealed record VendorQuotationListItem(
    QuotationRequest Request,
    QuotationRecipient Recipient,
    int RoomCount,
    int ItemCount,
    QuotationOffer? MyLatestOffer);

/// <summary>The catalog snapshot of a quoted variant and this company's active offer for it.</summary>
public sealed record QuotationVariantRow(
    SellerOffer? ActiveOffer,
    Product Product,
    ProductVariant Variant);

/// <summary>
/// The persistence port for S9 quotations. Every protected decision is a conditional statement or a
/// row lock (`LockRequestAsync`), so two requests that arrive together cannot both win (RACE-06/07).
/// </summary>
public interface IQuotationStore
{
    Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The database clock inside the current transaction (PostgreSQL <c>now()</c>, fixed at transaction
    /// start). Accept, expiry and assignment decisions use this, never the per-instance application
    /// clock, so two API instances with skewed clocks cannot disagree about "expired".
    /// </summary>
    Task<DateTimeOffset> GetTransactionNowAsync(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken);
    Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken);
    Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken);

    // Reference data (read only in this slice; no admin write route is in the 16 + PA-22 surface).
    Task<PropertyType?> FindPropertyTypeAsync(Guid id, CancellationToken cancellationToken);
    Task<RoomType?> FindRoomTypeAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<PropertyType>> ListPropertyTypesAsync(bool activeOnly, CancellationToken cancellationToken);
    Task<IReadOnlyList<RoomType>> ListRoomTypesAsync(bool activeOnly, CancellationToken cancellationToken);
    Task<bool> CategoryExistsAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> VariantExistsAsync(Guid id, CancellationToken cancellationToken);

    // Requests.
    Task AddRequestAsync(QuotationRequest request, IEnumerable<QuotationRoom> rooms, IEnumerable<QuotationItem> items, CancellationToken cancellationToken);
    Task<QuotationRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken);
    Task<QuotationRequest?> FindOwnedRequestAsync(Guid customerUserId, Guid id, CancellationToken cancellationToken);
    Task<QuotationRequest?> LockRequestAsync(Guid id, CancellationToken cancellationToken);
    Task ReplaceRoomsAsync(Guid requestId, IReadOnlyList<QuotationRoom> rooms, IReadOnlyList<QuotationItem> items, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuotationRoom>> ListRoomsAsync(Guid requestId, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuotationItem>> ListItemsAsync(IReadOnlyCollection<Guid> roomIds, CancellationToken cancellationToken);
    Task<(IReadOnlyList<QuotationRequestListItem> Items, int TotalCount)> ListCustomerRequestsAsync(
        Guid customerUserId,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);
    Task<(IReadOnlyList<VendorQuotationListItem> Items, int TotalCount)> ListVendorRequestsAsync(
        Guid companyId,
        IReadOnlyCollection<string> statuses,
        Guid? categoryId,
        string? city,
        bool? hasSubmittedOffer,
        DateTimeOffset? expiresBefore,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken);
    Task<QuotationRecipient?> FindRecipientAsync(Guid requestId, Guid companyId, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuotationRecipient>> ListRecipientsAsync(Guid requestId, CancellationToken cancellationToken);
    Task AddRecipientsAsync(IEnumerable<QuotationRecipient> recipients, CancellationToken cancellationToken);
    Task<Company?> FindCompanyAsync(Guid companyId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Company>> ListEligibleCompaniesAsync(string governorate, string city, CancellationToken cancellationToken);

    // Offers.
    Task<int> MaxOfferVersionAsync(Guid requestId, Guid companyId, CancellationToken cancellationToken);
    Task AddOfferAsync(QuotationOffer offer, IReadOnlyList<QuotationOfferItem> items, CancellationToken cancellationToken);
    Task ReplaceOfferItemsAsync(Guid offerId, IReadOnlyList<QuotationOfferItem> items, CancellationToken cancellationToken);
    Task<QuotationOffer?> FindOfferAsync(Guid id, CancellationToken cancellationToken);
    Task<QuotationOffer?> FindLatestOfferAsync(Guid requestId, Guid companyId, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuotationOffer>> ListOffersForRequestAsync(Guid requestId, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuotationOffer>> ListOffersForCompanyAsync(Guid requestId, Guid companyId, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuotationOfferItem>> ListOfferItemsAsync(Guid offerId, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuotationOfferItem>> ListOfferItemsForOffersAsync(IReadOnlyCollection<Guid> offerIds, CancellationToken cancellationToken);
    Task<bool> TryAcceptOfferAsync(Guid offerId, Guid companyId, int expectedVersion, DateTimeOffset now, CancellationToken cancellationToken);
    Task<bool> TrySupersedeForRevisionAsync(Guid offerId, int expectedVersion, DateTimeOffset now, CancellationToken cancellationToken);
    Task<bool> TryWithdrawOfferAsync(Guid offerId, Guid companyId, int expectedVersion, DateTimeOffset now, CancellationToken cancellationToken);
    Task<int> MarkOffersViewedAsync(Guid requestId, IReadOnlyCollection<Guid>? offerIds, DateTimeOffset now, CancellationToken cancellationToken);
    Task<int> SupersedeOtherOffersAsync(Guid requestId, Guid acceptedOfferId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<int> DeclineOpenOffersAsync(Guid requestId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<int> ExpireOpenOffersForRequestAsync(Guid requestId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuotationOffer>> ListOffersDueForExpiryAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken);
    Task<bool> TryExpireOfferAsync(Guid offerId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuotationRequest>> ListRequestsDueForExpiryAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken);
    Task<bool> TryExpireRequestAsync(Guid requestId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<QuotationVariantRow?> FindVariantForQuoteAsync(Guid companyId, Guid variantId, CancellationToken cancellationToken);

    // Idempotency (scope `quotation.accept`), same pattern as checkout and payments.
    Task AcquireIdempotencyLockAsync(string scope, string keyHash, CancellationToken cancellationToken);
    Task<IdempotencyRecord?> FindIdempotencyAsync(string scope, string keyHash, CancellationToken cancellationToken);
    Task AddIdempotencyAsync(IdempotencyRecord record, CancellationToken cancellationToken);
}
