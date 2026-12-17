using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S3;
using SouqSmart.Tests.S5;
using SouqSmart.Tests.S7;

namespace SouqSmart.Tests.S9;

/// <summary>
/// In-memory quotation port for the HTTP tests. It mirrors the scoping and conditional transitions
/// of the EF store; the row locks, unique indexes and parallel races are proven on PostgreSQL.
/// </summary>
public sealed class InMemoryQuotationStore(
    InMemoryCompanyStore companies,
    InMemoryCatalogStore catalog,
    InMemoryOffersStore offers,
    TimeProvider clock) : IQuotationStore
{
    private readonly object gate = new();
    private readonly Dictionary<string, long> sequences = [];

    public List<PropertyType> PropertyTypes { get; } = [];
    public List<RoomType> RoomTypes { get; } = [];
    public List<QuotationRequest> Requests { get; } = [];
    public List<QuotationRoom> Rooms { get; } = [];
    public List<QuotationItem> Items { get; } = [];
    public List<QuotationRecipient> Recipients { get; } = [];
    public List<QuotationOffer> Offers { get; } = [];
    public List<QuotationOfferItem> OfferItems { get; } = [];
    public List<AuditLog> Audits { get; } = [];
    public List<Notification> Notifications { get; } = [];
    public List<IdempotencyRecord> Idempotency { get; } = [];

    public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken) =>
        Task.FromResult<ITransactionScope>(new InMemoryTransactionScope());

    public Task<DateTimeOffset> GetTransactionNowAsync(CancellationToken cancellationToken) =>
        Task.FromResult(clock.GetUtcNow());

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken)
    {
        Audits.Add(audit);
        return Task.CompletedTask;
    }

    public Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken)
    {
        Notifications.Add(notification);
        return Task.CompletedTask;
    }

    public Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            sequences[sequence] = sequences.GetValueOrDefault(sequence) + 1;
            return Task.FromResult(sequences[sequence]);
        }
    }

    public Task<PropertyType?> FindPropertyTypeAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(PropertyTypes.FirstOrDefault(row => row.Id == id));

    public Task<RoomType?> FindRoomTypeAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(RoomTypes.FirstOrDefault(row => row.Id == id));

    public Task<IReadOnlyList<PropertyType>> ListPropertyTypesAsync(bool activeOnly, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PropertyType>>(PropertyTypes
            .Where(row => !activeOnly || row.IsActive)
            .OrderBy(row => row.SortOrder).ToArray());

    public Task<IReadOnlyList<RoomType>> ListRoomTypesAsync(bool activeOnly, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<RoomType>>(RoomTypes
            .Where(row => !activeOnly || row.IsActive)
            .OrderBy(row => row.SortOrder).ToArray());

    public Task<bool> CategoryExistsAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Categories.Any(row => row.Id == id));

    public Task<bool> VariantExistsAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Variants.Any(row => row.Id == id));

    public Task AddRequestAsync(
        QuotationRequest request, IEnumerable<QuotationRoom> rooms, IEnumerable<QuotationItem> items, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        Rooms.AddRange(rooms);
        Items.AddRange(items);
        return Task.CompletedTask;
    }

    public Task<QuotationRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Requests.FirstOrDefault(row => row.Id == id));

    public Task<QuotationRequest?> FindOwnedRequestAsync(Guid customerUserId, Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Requests.FirstOrDefault(row => row.Id == id && row.CustomerUserId == customerUserId));

    public Task<QuotationRequest?> LockRequestAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Requests.FirstOrDefault(row => row.Id == id));

    public Task ReplaceRoomsAsync(
        Guid requestId, IReadOnlyList<QuotationRoom> rooms, IReadOnlyList<QuotationItem> items, CancellationToken cancellationToken)
    {
        var oldRoomIds = Rooms.Where(row => row.QuotationRequestId == requestId).Select(row => row.Id).ToHashSet();
        Rooms.RemoveAll(row => row.QuotationRequestId == requestId);
        Items.RemoveAll(row => oldRoomIds.Contains(row.QuotationRoomId));
        Rooms.AddRange(rooms);
        Items.AddRange(items);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<QuotationRoom>> ListRoomsAsync(Guid requestId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<QuotationRoom>>(Rooms
            .Where(row => row.QuotationRequestId == requestId)
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToArray());

    public Task<IReadOnlyList<QuotationItem>> ListItemsAsync(IReadOnlyCollection<Guid> roomIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<QuotationItem>>(Items
            .Where(row => roomIds.Contains(row.QuotationRoomId))
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToArray());

    public Task<(IReadOnlyList<QuotationRequestListItem> Items, int TotalCount)> ListCustomerRequestsAsync(
        Guid customerUserId,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = Requests.Where(row => row.CustomerUserId == customerUserId);
        if (statuses.Count > 0)
        {
            var parsed = statuses.Select(status => Enum.Parse<QuotationRequestStatus>(status, true)).ToHashSet();
            query = query.Where(row => parsed.Contains(row.Status));
        }

        if (createdFrom is { } from) query = query.Where(row => row.CreatedAt >= from);
        if (createdTo is { } to) query = query.Where(row => row.CreatedAt <= to);

        var descending = sort.StartsWith('-');
        var field = descending ? sort[1..] : sort;
        var ordered = (field switch
        {
            "expiresAt" => descending ? query.OrderByDescending(row => row.ExpiresAt) : query.OrderBy(row => row.ExpiresAt),
            "status" => descending ? query.OrderByDescending(row => row.Status) : query.OrderBy(row => row.Status),
            _ => descending ? query.OrderByDescending(row => row.CreatedAt) : query.OrderBy(row => row.CreatedAt),
        }).ThenBy(row => row.Id).ToArray();

        var page = ordered.Skip((pageIndex - 1) * pageSize).Take(pageSize).Select(request => new QuotationRequestListItem(
            request,
            Rooms.Count(room => room.QuotationRequestId == request.Id),
            Items.Count(item => Rooms.Any(room => room.Id == item.QuotationRoomId && room.QuotationRequestId == request.Id)),
            Offers.Count(offer => offer.QuotationRequestId == request.Id && offer.Status != QuotationOfferStatus.Draft))).ToArray();
        return Task.FromResult<(IReadOnlyList<QuotationRequestListItem>, int)>((page, ordered.Length));
    }

    public Task<(IReadOnlyList<VendorQuotationListItem> Items, int TotalCount)> ListVendorRequestsAsync(
        Guid companyId,
        IReadOnlyCollection<string> statuses,
        Guid? categoryId,
        string? city,
        bool? hasSubmittedOffer,
        DateTimeOffset? expiresBefore,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var rows = Recipients
            .Where(recipient => recipient.CompanyId == companyId)
            .Select(recipient => (Recipient: recipient, Request: Requests.FirstOrDefault(request => request.Id == recipient.QuotationRequestId)))
            .Where(row => row.Request is not null)
            .Select(row => (row.Recipient, Request: row.Request!))
            .AsEnumerable();

        if (statuses.Count > 0)
        {
            var parsed = statuses.Select(status => Enum.Parse<QuotationRequestStatus>(status, true)).ToHashSet();
            rows = rows.Where(row => parsed.Contains(row.Request.Status));
        }

        if (!string.IsNullOrWhiteSpace(city)) rows = rows.Where(row => row.Request.City == city);
        if (expiresBefore is { } before) rows = rows.Where(row => row.Request.ExpiresAt <= before);
        if (categoryId is { } category)
        {
            rows = rows.Where(row => Items.Any(item =>
                item.CategoryId == category && Rooms.Any(room => room.Id == item.QuotationRoomId && room.QuotationRequestId == row.Request.Id)));
        }

        if (hasSubmittedOffer is { } hasOffer)
        {
            rows = rows.Where(row => Offers.Any(offer =>
                offer.QuotationRequestId == row.Request.Id && offer.CompanyId == companyId
                && offer.Status != QuotationOfferStatus.Draft) == hasOffer);
        }

        var descending = sort.StartsWith('-');
        var field = descending ? sort[1..] : sort;
        var ordered = (field switch
        {
            "createdAt" => descending ? rows.OrderByDescending(row => row.Request.CreatedAt) : rows.OrderBy(row => row.Request.CreatedAt),
            "status" => descending ? rows.OrderByDescending(row => row.Request.Status) : rows.OrderBy(row => row.Request.Status),
            _ => descending ? rows.OrderByDescending(row => row.Request.ExpiresAt) : rows.OrderBy(row => row.Request.ExpiresAt),
        }).ThenBy(row => row.Request.Id).ToArray();

        var page = ordered.Skip((pageIndex - 1) * pageSize).Take(pageSize).Select(row => new VendorQuotationListItem(
            row.Request,
            row.Recipient,
            Rooms.Count(room => room.QuotationRequestId == row.Request.Id),
            Items.Count(item => Rooms.Any(room => room.Id == item.QuotationRoomId && room.QuotationRequestId == row.Request.Id)),
            Offers.Where(offer => offer.QuotationRequestId == row.Request.Id && offer.CompanyId == companyId)
                .OrderByDescending(offer => offer.Version).FirstOrDefault())).ToArray();
        return Task.FromResult<(IReadOnlyList<VendorQuotationListItem>, int)>((page, ordered.Length));
    }

    public Task<QuotationRecipient?> FindRecipientAsync(Guid requestId, Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult(Recipients.FirstOrDefault(row => row.QuotationRequestId == requestId && row.CompanyId == companyId));

    public Task<IReadOnlyList<QuotationRecipient>> ListRecipientsAsync(Guid requestId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<QuotationRecipient>>(Recipients
            .Where(row => row.QuotationRequestId == requestId)
            .OrderBy(row => row.CreatedAt).ToArray());

    public Task AddRecipientsAsync(IEnumerable<QuotationRecipient> recipients, CancellationToken cancellationToken)
    {
        foreach (var recipient in recipients)
        {
            if (Recipients.Any(row => row.QuotationRequestId == recipient.QuotationRequestId && row.CompanyId == recipient.CompanyId))
            {
                throw new SouqSmart.Domain.Exceptions.BusinessRuleException(SouqSmart.Domain.Localization.ErrorCodes.Conflict);
            }

            Recipients.Add(recipient);
        }

        return Task.CompletedTask;
    }

    public Task<Company?> FindCompanyAsync(Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult(companies.Companies.FirstOrDefault(row => row.Id == companyId));

    public Task<IReadOnlyList<Company>> ListEligibleCompaniesAsync(string governorate, string city, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Company>>(companies.Companies
            .Where(company => company.Status == CompanyStatus.Approved && !company.SellingPaused)
            .Where(company => companies.Areas.Any(area => area.CompanyId == company.Id && area.IsActive
                && area.Governorate == governorate && (area.City == city || area.City == "")))
            .OrderBy(company => company.Slug).ToArray());

    public Task<int> MaxOfferVersionAsync(Guid requestId, Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult(Offers.Where(row => row.QuotationRequestId == requestId && row.CompanyId == companyId)
            .Select(row => row.Version).DefaultIfEmpty(0).Max());

    public Task AddOfferAsync(QuotationOffer offer, IReadOnlyList<QuotationOfferItem> items, CancellationToken cancellationToken)
    {
        Offers.Add(offer);
        OfferItems.AddRange(items);
        return Task.CompletedTask;
    }

    public Task ReplaceOfferItemsAsync(Guid offerId, IReadOnlyList<QuotationOfferItem> items, CancellationToken cancellationToken)
    {
        OfferItems.RemoveAll(row => row.QuotationOfferId == offerId);
        OfferItems.AddRange(items);
        return Task.CompletedTask;
    }

    public Task<QuotationOffer?> FindOfferAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Offers.FirstOrDefault(row => row.Id == id));

    public Task<QuotationOffer?> FindLatestOfferAsync(Guid requestId, Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult(Offers.Where(row => row.QuotationRequestId == requestId && row.CompanyId == companyId)
            .OrderByDescending(row => row.Version).FirstOrDefault());

    public Task<IReadOnlyList<QuotationOffer>> ListOffersForRequestAsync(Guid requestId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<QuotationOffer>>(Offers
            .Where(row => row.QuotationRequestId == requestId)
            .OrderBy(row => row.Version).ToArray());

    public Task<IReadOnlyList<QuotationOffer>> ListOffersForCompanyAsync(Guid requestId, Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<QuotationOffer>>(Offers
            .Where(row => row.QuotationRequestId == requestId && row.CompanyId == companyId)
            .OrderBy(row => row.Version).ToArray());

    public Task<IReadOnlyList<QuotationOfferItem>> ListOfferItemsAsync(Guid offerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<QuotationOfferItem>>(OfferItems
            .Where(row => row.QuotationOfferId == offerId)
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToArray());

    public Task<IReadOnlyList<QuotationOfferItem>> ListOfferItemsForOffersAsync(
        IReadOnlyCollection<Guid> offerIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<QuotationOfferItem>>(OfferItems
            .Where(row => offerIds.Contains(row.QuotationOfferId))
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToArray());

    public Task<bool> TryAcceptOfferAsync(Guid offerId, Guid companyId, int expectedVersion, DateTimeOffset now, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            var offer = Offers.FirstOrDefault(row => row.Id == offerId && row.CompanyId == companyId
                && row.Version == expectedVersion && row.IsAcceptable);
            if (offer is null) return Task.FromResult(false);
            if (Offers.Any(row => row.QuotationRequestId == offer.QuotationRequestId
                                  && row.Status == QuotationOfferStatus.Accepted))
            {
                return Task.FromResult(false);
            }

            offer.Accept(now);
            return Task.FromResult(true);
        }
    }

    public Task<bool> TrySupersedeForRevisionAsync(Guid offerId, int expectedVersion, DateTimeOffset now, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            var offer = Offers.FirstOrDefault(row => row.Id == offerId && row.Version == expectedVersion && row.IsAcceptable);
            if (offer is null) return Task.FromResult(false);
            offer.Supersede(now);
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryWithdrawOfferAsync(Guid offerId, Guid companyId, int expectedVersion, DateTimeOffset now, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            var offer = Offers.FirstOrDefault(row => row.Id == offerId && row.CompanyId == companyId
                && row.Version == expectedVersion && row.IsAcceptable);
            if (offer is null) return Task.FromResult(false);
            offer.Withdraw(now);
            return Task.FromResult(true);
        }
    }

    public Task<int> MarkOffersViewedAsync(Guid requestId, IReadOnlyCollection<Guid>? offerIds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var count = 0;
        foreach (var offer in Offers.Where(row => row.QuotationRequestId == requestId
                     && row.Status == QuotationOfferStatus.Submitted
                     && (offerIds is null || offerIds.Contains(row.Id))))
        {
            offer.MarkViewed(now);
            count++;
        }

        return Task.FromResult(count);
    }

    public Task<int> SupersedeOtherOffersAsync(Guid requestId, Guid acceptedOfferId, DateTimeOffset now, CancellationToken cancellationToken) =>
        Task.FromResult(TransitionOpen(requestId, acceptedOfferId, now, offer => offer.Supersede(now)));

    public Task<int> DeclineOpenOffersAsync(Guid requestId, DateTimeOffset now, CancellationToken cancellationToken) =>
        Task.FromResult(TransitionOpen(requestId, null, now, offer => offer.Decline(now)));

    public Task<int> ExpireOpenOffersForRequestAsync(Guid requestId, DateTimeOffset now, CancellationToken cancellationToken) =>
        Task.FromResult(TransitionOpen(requestId, null, now, offer => offer.Expire(now)));

    private int TransitionOpen(Guid requestId, Guid? exceptOfferId, DateTimeOffset now, Action<QuotationOffer> transition)
    {
        var count = 0;
        foreach (var offer in Offers.Where(row => row.QuotationRequestId == requestId
                     && row.Id != exceptOfferId && row.IsAcceptable).ToArray())
        {
            transition(offer);
            count++;
        }

        return count;
    }

    public Task<IReadOnlyList<QuotationOffer>> ListOffersDueForExpiryAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<QuotationOffer>>(Offers
            .Where(row => row.IsAcceptable && row.ValidUntil < now)
            .OrderBy(row => row.ValidUntil).Take(batchSize).ToArray());

    public Task<bool> TryExpireOfferAsync(Guid offerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            var offer = Offers.FirstOrDefault(row => row.Id == offerId && row.IsAcceptable && row.ValidUntil < now);
            if (offer is null) return Task.FromResult(false);
            offer.Expire(now);
            return Task.FromResult(true);
        }
    }

    public Task<IReadOnlyList<QuotationRequest>> ListRequestsDueForExpiryAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<QuotationRequest>>(Requests
            .Where(row => row.Status is QuotationRequestStatus.Submitted or QuotationRequestStatus.Open
                or QuotationRequestStatus.OffersReceived && row.ExpiresAt < now)
            .OrderBy(row => row.ExpiresAt).Take(batchSize).ToArray());

    public Task<bool> TryExpireRequestAsync(Guid requestId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            var request = Requests.FirstOrDefault(row => row.Id == requestId
                && row.Status is QuotationRequestStatus.Submitted or QuotationRequestStatus.Open or QuotationRequestStatus.OffersReceived
                && row.ExpiresAt < now);
            if (request is null) return Task.FromResult(false);
            request.Expire(now);
            return Task.FromResult(true);
        }
    }

    public Task<QuotationVariantRow?> FindVariantForQuoteAsync(Guid companyId, Guid variantId, CancellationToken cancellationToken)
    {
        var variant = catalog.Variants.FirstOrDefault(row => row.Id == variantId);
        if (variant is null) return Task.FromResult<QuotationVariantRow?>(null);
        var product = catalog.Products.FirstOrDefault(row => row.Id == variant.ProductId);
        if (product is null) return Task.FromResult<QuotationVariantRow?>(null);
        var offer = offers.Offers
            .Where(row => row.CompanyId == companyId && row.ProductVariantId == variantId
                          && row.Status == OfferStatus.Active && row.ArchivedAt == null)
            .OrderByDescending(row => row.CreatedAt).FirstOrDefault();
        return Task.FromResult<QuotationVariantRow?>(new QuotationVariantRow(offer, product, variant));
    }

    public Task AcquireIdempotencyLockAsync(string scope, string keyHash, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<IdempotencyRecord?> FindIdempotencyAsync(string scope, string keyHash, CancellationToken cancellationToken) =>
        Task.FromResult(Idempotency.FirstOrDefault(row => row.Scope == scope && row.KeyHash == keyHash));

    public Task AddIdempotencyAsync(IdempotencyRecord record, CancellationToken cancellationToken)
    {
        Idempotency.Add(record);
        return Task.CompletedTask;
    }
}
