using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>
/// PostgreSQL implementation of the quotation port. Accept, revision, withdraw and expiry are
/// conditional statements, and accept/expire/submit take the request row lock (RACE-06/07). The
/// partial unique index on accepted offers is the backstop the database enforces itself.
/// </summary>
public sealed class QuotationStore(SouqSmartDbContext db) : IQuotationStore
{
    public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken) => BeginAsync(cancellationToken);

    public async Task<DateTimeOffset> GetTransactionNowAsync(CancellationToken cancellationToken) =>
        await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT now() AS \"Value\"").SingleAsync(cancellationToken);

    private async Task<ITransactionScope> BeginAsync(CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        return new QuotationTransactionScope(transaction);
    }

    private sealed class QuotationTransactionScope(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction)
        : ITransactionScope
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // xmin moved under us (two tabs editing one draft or one offer): the caller reloads.
            throw new SouqSmart.Domain.Exceptions.BusinessRuleException(
                SouqSmart.Domain.Localization.ErrorCodes.ConcurrencyConflict);
        }
    }

    public Task AddAuditAsync(AuditLog audit, CancellationToken cancellationToken)
    {
        db.AuditLogs.Add(audit);
        return Task.CompletedTask;
    }

    public Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken)
    {
        db.Notifications.Add(notification);
        return Task.CompletedTask;
    }

    public async Task<long> NextSequenceAsync(string sequence, CancellationToken cancellationToken)
    {
        if (sequence != "quotation_numbers")
        {
            throw new ArgumentOutOfRangeException(nameof(sequence), sequence, "unknown sequence");
        }

        return await db.Database
            .SqlQuery<long>($"SELECT nextval('quotation_numbers') AS \"Value\"")
            .SingleAsync(cancellationToken);
    }

    public Task<PropertyType?> FindPropertyTypeAsync(Guid id, CancellationToken cancellationToken) =>
        db.PropertyTypes.FirstOrDefaultAsync(row => row.Id == id, cancellationToken);

    public Task<RoomType?> FindRoomTypeAsync(Guid id, CancellationToken cancellationToken) =>
        db.RoomTypes.FirstOrDefaultAsync(row => row.Id == id, cancellationToken);

    public async Task<IReadOnlyList<PropertyType>> ListPropertyTypesAsync(bool activeOnly, CancellationToken cancellationToken) =>
        await db.PropertyTypes.AsNoTracking()
            .Where(row => !activeOnly || row.IsActive)
            .OrderBy(row => row.SortOrder).ThenBy(row => row.Slug)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<RoomType>> ListRoomTypesAsync(bool activeOnly, CancellationToken cancellationToken) =>
        await db.RoomTypes.AsNoTracking()
            .Where(row => !activeOnly || row.IsActive)
            .OrderBy(row => row.SortOrder).ThenBy(row => row.Slug)
            .ToListAsync(cancellationToken);

    public Task<bool> CategoryExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.Categories.AsNoTracking().AnyAsync(row => row.Id == id, cancellationToken);

    public Task<bool> VariantExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.ProductVariants.AsNoTracking().AnyAsync(row => row.Id == id, cancellationToken);

    public Task AddRequestAsync(
        QuotationRequest request,
        IEnumerable<QuotationRoom> rooms,
        IEnumerable<QuotationItem> items,
        CancellationToken cancellationToken)
    {
        db.QuotationRequests.Add(request);
        db.QuotationRooms.AddRange(rooms);
        db.QuotationItems.AddRange(items);
        return Task.CompletedTask;
    }

    public Task<QuotationRequest?> FindRequestAsync(Guid id, CancellationToken cancellationToken) =>
        db.QuotationRequests.FirstOrDefaultAsync(row => row.Id == id, cancellationToken);

    public Task<QuotationRequest?> FindOwnedRequestAsync(Guid customerUserId, Guid id, CancellationToken cancellationToken) =>
        db.QuotationRequests.FirstOrDefaultAsync(row => row.Id == id && row.CustomerUserId == customerUserId, cancellationToken);

    /// <summary>`SELECT … FOR UPDATE` on the request row (RACE-06/07). Must run inside a transaction.</summary>
    public Task<QuotationRequest?> LockRequestAsync(Guid id, CancellationToken cancellationToken) =>
        db.QuotationRequests
            .FromSqlInterpolated($"SELECT *, xmin FROM quotation_requests WHERE id = {id} FOR UPDATE")
            .FirstOrDefaultAsync(cancellationToken);

    public async Task ReplaceRoomsAsync(
        Guid requestId,
        IReadOnlyList<QuotationRoom> rooms,
        IReadOnlyList<QuotationItem> items,
        CancellationToken cancellationToken)
    {
        var roomIds = await db.QuotationRooms.Where(row => row.QuotationRequestId == requestId)
            .Select(row => row.Id).ToListAsync(cancellationToken);

        if (roomIds.Count > 0)
        {
            var oldItems = await db.QuotationItems.Where(row => roomIds.Contains(row.QuotationRoomId))
                .ToListAsync(cancellationToken);
            db.QuotationItems.RemoveRange(oldItems);
        }

        var oldRooms = await db.QuotationRooms.Where(row => row.QuotationRequestId == requestId)
            .ToListAsync(cancellationToken);
        db.QuotationRooms.RemoveRange(oldRooms);

        db.QuotationRooms.AddRange(rooms);
        db.QuotationItems.AddRange(items);
    }

    public async Task<IReadOnlyList<QuotationRoom>> ListRoomsAsync(Guid requestId, CancellationToken cancellationToken) =>
        await db.QuotationRooms.AsNoTracking()
            .Where(row => row.QuotationRequestId == requestId)
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<QuotationItem>> ListItemsAsync(
        IReadOnlyCollection<Guid> roomIds,
        CancellationToken cancellationToken) =>
        await db.QuotationItems.AsNoTracking()
            .Where(row => roomIds.Contains(row.QuotationRoomId))
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

    public async Task<(IReadOnlyList<QuotationRequestListItem> Items, int TotalCount)> ListCustomerRequestsAsync(
        Guid customerUserId,
        IReadOnlyCollection<string> statuses,
        DateTimeOffset? createdFrom,
        DateTimeOffset? createdTo,
        string sort,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.QuotationRequests.AsNoTracking().Where(row => row.CustomerUserId == customerUserId);
        query = ApplyStatuses(query, statuses);
        if (createdFrom is { } from) query = query.Where(row => row.CreatedAt >= from);
        if (createdTo is { } to) query = query.Where(row => row.CreatedAt <= to);

        var total = await query.CountAsync(cancellationToken);
        query = ApplyRequestSort(query, sort);
        var rows = await query.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        var ids = rows.Select(row => row.Id).ToArray();
        var roomCounts = await db.QuotationRooms.AsNoTracking()
            .Where(row => ids.Contains(row.QuotationRequestId))
            .GroupBy(row => row.QuotationRequestId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);
        var itemCounts = await (
            from item in db.QuotationItems.AsNoTracking()
            join room in db.QuotationRooms.AsNoTracking() on item.QuotationRoomId equals room.Id
            where ids.Contains(room.QuotationRequestId)
            group item by room.QuotationRequestId into grouped
            select new { grouped.Key, Count = grouped.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);
        var offerCounts = await db.QuotationOffers.AsNoTracking()
            .Where(row => ids.Contains(row.QuotationRequestId) && row.Status != QuotationOfferStatus.Draft)
            .GroupBy(row => row.QuotationRequestId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);

        var items = rows.Select(row => new QuotationRequestListItem(
            row,
            roomCounts.GetValueOrDefault(row.Id),
            itemCounts.GetValueOrDefault(row.Id),
            offerCounts.GetValueOrDefault(row.Id))).ToArray();

        return (items, total);
    }

    public async Task<(IReadOnlyList<VendorQuotationListItem> Items, int TotalCount)> ListVendorRequestsAsync(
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
        var query =
            from recipient in db.QuotationRecipients.AsNoTracking()
            join request in db.QuotationRequests.AsNoTracking() on recipient.QuotationRequestId equals request.Id
            where recipient.CompanyId == companyId
            select new { recipient, request };

        if (statuses.Count > 0)
        {
            var parsed = statuses.Select(status => ParseStatus<QuotationRequestStatus>(status)).ToArray();
            query = query.Where(row => parsed.Contains(row.request.Status));
        }

        if (!string.IsNullOrWhiteSpace(city)) query = query.Where(row => row.request.City == city);
        if (expiresBefore is { } before) query = query.Where(row => row.request.ExpiresAt <= before);

        if (categoryId is { } category)
        {
            query = query.Where(row => (
                from item in db.QuotationItems.AsNoTracking()
                join room in db.QuotationRooms.AsNoTracking() on item.QuotationRoomId equals room.Id
                where room.QuotationRequestId == row.request.Id && item.CategoryId == category
                select item.Id).Any());
        }

        if (hasSubmittedOffer is { } hasOffer)
        {
            query = query.Where(row => (
                from offer in db.QuotationOffers.AsNoTracking()
                where offer.QuotationRequestId == row.request.Id
                      && offer.CompanyId == companyId
                      && offer.Status != QuotationOfferStatus.Draft
                select offer.Id).Any() == hasOffer);
        }

        var total = await query.CountAsync(cancellationToken);

        query = sort.StartsWith("-", StringComparison.Ordinal)
            ? sort["-".Length..] switch
            {
                "createdAt" => query.OrderByDescending(row => row.request.CreatedAt),
                "status" => query.OrderByDescending(row => row.request.Status),
                _ => query.OrderByDescending(row => row.request.ExpiresAt),
            }
            : sort switch
            {
                "createdAt" => query.OrderBy(row => row.request.CreatedAt),
                "status" => query.OrderBy(row => row.request.Status),
                _ => query.OrderBy(row => row.request.ExpiresAt),
            };

        var rows = await query.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.request.Id).ToArray();

        var roomCounts = await db.QuotationRooms.AsNoTracking()
            .Where(row => ids.Contains(row.QuotationRequestId))
            .GroupBy(row => row.QuotationRequestId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);
        var itemCounts = await (
            from item in db.QuotationItems.AsNoTracking()
            join room in db.QuotationRooms.AsNoTracking() on item.QuotationRoomId equals room.Id
            where ids.Contains(room.QuotationRequestId)
            group item by room.QuotationRequestId into grouped
            select new { grouped.Key, Count = grouped.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);

        var offers = await db.QuotationOffers.AsNoTracking()
            .Where(row => ids.Contains(row.QuotationRequestId) && row.CompanyId == companyId)
            .ToListAsync(cancellationToken);
        var latestByRequest = offers
            .GroupBy(row => row.QuotationRequestId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(offer => offer.Version).First());

        var items = rows.Select(row => new VendorQuotationListItem(
            row.request,
            row.recipient,
            roomCounts.GetValueOrDefault(row.request.Id),
            itemCounts.GetValueOrDefault(row.request.Id),
            latestByRequest.GetValueOrDefault(row.request.Id))).ToArray();

        return (items, total);
    }

    public Task<QuotationRecipient?> FindRecipientAsync(Guid requestId, Guid companyId, CancellationToken cancellationToken) =>
        db.QuotationRecipients.FirstOrDefaultAsync(
            row => row.QuotationRequestId == requestId && row.CompanyId == companyId, cancellationToken);

    public async Task<IReadOnlyList<QuotationRecipient>> ListRecipientsAsync(Guid requestId, CancellationToken cancellationToken) =>
        await db.QuotationRecipients.AsNoTracking()
            .Where(row => row.QuotationRequestId == requestId)
            .OrderBy(row => row.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task AddRecipientsAsync(IEnumerable<QuotationRecipient> recipients, CancellationToken cancellationToken)
    {
        db.QuotationRecipients.AddRange(recipients);
        return Task.CompletedTask;
    }

    public Task<Company?> FindCompanyAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.Companies.FirstOrDefaultAsync(row => row.Id == companyId, cancellationToken);

    public async Task<IReadOnlyList<Company>> ListEligibleCompaniesAsync(
        string governorate, string city, CancellationToken cancellationToken) =>
        await db.Companies.AsNoTracking()
            .Where(company => company.Status == CompanyStatus.Approved && !company.SellingPaused)
            .Where(company => db.ServiceAreas.Any(area =>
                area.CompanyId == company.Id
                && area.IsActive
                && area.Governorate == governorate
                && (area.City == city || area.City == "")))
            .OrderBy(company => company.Slug)
            .ToListAsync(cancellationToken);

    public async Task<int> MaxOfferVersionAsync(Guid requestId, Guid companyId, CancellationToken cancellationToken) =>
        await db.QuotationOffers.AsNoTracking()
            .Where(row => row.QuotationRequestId == requestId && row.CompanyId == companyId)
            .MaxAsync(row => (int?)row.Version, cancellationToken) ?? 0;

    public Task AddOfferAsync(
        QuotationOffer offer,
        IReadOnlyList<QuotationOfferItem> items,
        CancellationToken cancellationToken)
    {
        db.QuotationOffers.Add(offer);
        db.QuotationOfferItems.AddRange(items);
        return Task.CompletedTask;
    }

    public async Task ReplaceOfferItemsAsync(
        Guid offerId,
        IReadOnlyList<QuotationOfferItem> items,
        CancellationToken cancellationToken)
    {
        await db.QuotationOfferItems.Where(row => row.QuotationOfferId == offerId).ExecuteDeleteAsync(cancellationToken);
        db.QuotationOfferItems.AddRange(items);
    }

    public Task<QuotationOffer?> FindOfferAsync(Guid id, CancellationToken cancellationToken) =>
        db.QuotationOffers.FirstOrDefaultAsync(row => row.Id == id, cancellationToken);

    public Task<QuotationOffer?> FindLatestOfferAsync(Guid requestId, Guid companyId, CancellationToken cancellationToken) =>
        db.QuotationOffers.AsNoTracking()
            .Where(row => row.QuotationRequestId == requestId && row.CompanyId == companyId)
            .OrderByDescending(row => row.Version)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<QuotationOffer>> ListOffersForRequestAsync(
        Guid requestId, CancellationToken cancellationToken) =>
        await db.QuotationOffers.AsNoTracking()
            .Where(row => row.QuotationRequestId == requestId)
            .OrderBy(row => row.Version)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<QuotationOffer>> ListOffersForCompanyAsync(
        Guid requestId, Guid companyId, CancellationToken cancellationToken) =>
        await db.QuotationOffers.AsNoTracking()
            .Where(row => row.QuotationRequestId == requestId && row.CompanyId == companyId)
            .OrderBy(row => row.Version)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<QuotationOfferItem>> ListOfferItemsAsync(
        Guid offerId, CancellationToken cancellationToken) =>
        await db.QuotationOfferItems.AsNoTracking()
            .Where(row => row.QuotationOfferId == offerId)
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<QuotationOfferItem>> ListOfferItemsForOffersAsync(
        IReadOnlyCollection<Guid> offerIds, CancellationToken cancellationToken) =>
        await db.QuotationOfferItems.AsNoTracking()
            .Where(row => offerIds.Contains(row.QuotationOfferId))
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

    public async Task<bool> TryAcceptOfferAsync(
        Guid offerId,
        Guid companyId,
        int expectedVersion,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var affected = await db.QuotationOffers
            .Where(row => row.Id == offerId
                          && row.CompanyId == companyId
                          && row.Version == expectedVersion
                          && (row.Status == QuotationOfferStatus.Submitted || row.Status == QuotationOfferStatus.Viewed))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.Status, QuotationOfferStatus.Accepted)
                    .SetProperty(row => row.DecidedAt, now)
                    .SetProperty(row => row.UpdatedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public async Task<bool> TrySupersedeForRevisionAsync(
        Guid offerId,
        int expectedVersion,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var affected = await db.QuotationOffers
            .Where(row => row.Id == offerId
                          && row.Version == expectedVersion
                          && (row.Status == QuotationOfferStatus.Submitted || row.Status == QuotationOfferStatus.Viewed))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.Status, QuotationOfferStatus.Superseded)
                    .SetProperty(row => row.DecidedAt, now)
                    .SetProperty(row => row.UpdatedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public async Task<bool> TryWithdrawOfferAsync(
        Guid offerId,
        Guid companyId,
        int expectedVersion,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var affected = await db.QuotationOffers
            .Where(row => row.Id == offerId
                          && row.CompanyId == companyId
                          && row.Version == expectedVersion
                          && (row.Status == QuotationOfferStatus.Submitted || row.Status == QuotationOfferStatus.Viewed))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.Status, QuotationOfferStatus.Withdrawn)
                    .SetProperty(row => row.DecidedAt, now)
                    .SetProperty(row => row.UpdatedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public async Task<int> MarkOffersViewedAsync(
        Guid requestId,
        IReadOnlyCollection<Guid>? offerIds,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var query = db.QuotationOffers
            .Where(row => row.QuotationRequestId == requestId && row.Status == QuotationOfferStatus.Submitted);

        if (offerIds is not null)
        {
            var ids = offerIds.ToArray();
            query = query.Where(row => ids.Contains(row.Id));
        }

        return await query.ExecuteUpdateAsync(
            setters => setters
                .SetProperty(row => row.Status, QuotationOfferStatus.Viewed)
                .SetProperty(row => row.UpdatedAt, now),
            cancellationToken);
    }

    public async Task<int> SupersedeOtherOffersAsync(
        Guid requestId,
        Guid acceptedOfferId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await db.QuotationOffers
            .Where(row => row.QuotationRequestId == requestId
                          && row.Id != acceptedOfferId
                          && (row.Status == QuotationOfferStatus.Submitted || row.Status == QuotationOfferStatus.Viewed))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.Status, QuotationOfferStatus.Superseded)
                    .SetProperty(row => row.DecidedAt, now)
                    .SetProperty(row => row.UpdatedAt, now),
                cancellationToken);

    public async Task<int> DeclineOpenOffersAsync(
        Guid requestId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await db.QuotationOffers
            .Where(row => row.QuotationRequestId == requestId
                          && (row.Status == QuotationOfferStatus.Submitted || row.Status == QuotationOfferStatus.Viewed))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.Status, QuotationOfferStatus.Declined)
                    .SetProperty(row => row.DecidedAt, now)
                    .SetProperty(row => row.UpdatedAt, now),
                cancellationToken);

    public async Task<int> ExpireOpenOffersForRequestAsync(
        Guid requestId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await db.QuotationOffers
            .Where(row => row.QuotationRequestId == requestId
                          && (row.Status == QuotationOfferStatus.Submitted || row.Status == QuotationOfferStatus.Viewed))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.Status, QuotationOfferStatus.Expired)
                    .SetProperty(row => row.DecidedAt, now)
                    .SetProperty(row => row.UpdatedAt, now),
                cancellationToken);

    public async Task<IReadOnlyList<QuotationOffer>> ListOffersDueForExpiryAsync(
        DateTimeOffset now, int batchSize, CancellationToken cancellationToken) =>
        await db.QuotationOffers.AsNoTracking()
            .Where(row => (row.Status == QuotationOfferStatus.Submitted || row.Status == QuotationOfferStatus.Viewed)
                          && row.ValidUntil < now)
            .OrderBy(row => row.ValidUntil)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

    public async Task<bool> TryExpireOfferAsync(Guid offerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var affected = await db.QuotationOffers
            .Where(row => row.Id == offerId
                          && (row.Status == QuotationOfferStatus.Submitted || row.Status == QuotationOfferStatus.Viewed)
                          && row.ValidUntil < now)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.Status, QuotationOfferStatus.Expired)
                    .SetProperty(row => row.DecidedAt, now)
                    .SetProperty(row => row.UpdatedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public async Task<IReadOnlyList<QuotationRequest>> ListRequestsDueForExpiryAsync(
        DateTimeOffset now, int batchSize, CancellationToken cancellationToken) =>
        await db.QuotationRequests.AsNoTracking()
            .Where(row => (row.Status == QuotationRequestStatus.Submitted
                           || row.Status == QuotationRequestStatus.Open
                           || row.Status == QuotationRequestStatus.OffersReceived)
                          && row.ExpiresAt < now)
            .OrderBy(row => row.ExpiresAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

    public async Task<bool> TryExpireRequestAsync(Guid requestId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var affected = await db.QuotationRequests
            .Where(row => row.Id == requestId
                          && (row.Status == QuotationRequestStatus.Submitted
                              || row.Status == QuotationRequestStatus.Open
                              || row.Status == QuotationRequestStatus.OffersReceived)
                          && row.ExpiresAt < now)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.Status, QuotationRequestStatus.Expired)
                    .SetProperty(row => row.ClosedAt, now)
                    .SetProperty(row => row.UpdatedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public async Task<QuotationVariantRow?> FindVariantForQuoteAsync(
        Guid companyId, Guid variantId, CancellationToken cancellationToken)
    {
        var variant = await db.ProductVariants.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == variantId, cancellationToken);
        if (variant is null) return null;

        var product = await db.Products.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == variant.ProductId, cancellationToken);
        if (product is null) return null;

        var offer = await db.SellerOffers.AsNoTracking()
            .Where(row => row.CompanyId == companyId
                          && row.ProductVariantId == variantId
                          && row.Status == OfferStatus.Active
                          && row.ArchivedAt == null)
            .OrderByDescending(row => row.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return new QuotationVariantRow(offer, product, variant);
    }

    public async Task AcquireIdempotencyLockAsync(
        string scope, string keyHash, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({scope + ":" + keyHash}, 0))",
            cancellationToken);

    public Task<IdempotencyRecord?> FindIdempotencyAsync(
        string scope, string keyHash, CancellationToken cancellationToken) =>
        db.IdempotencyRecords.FirstOrDefaultAsync(
            record => record.Scope == scope && record.KeyHash == keyHash, cancellationToken);

    public Task AddIdempotencyAsync(IdempotencyRecord record, CancellationToken cancellationToken)
    {
        db.IdempotencyRecords.Add(record);
        return Task.CompletedTask;
    }

    private static IQueryable<QuotationRequest> ApplyStatuses(
        IQueryable<QuotationRequest> query, IReadOnlyCollection<string> statuses)
    {
        if (statuses.Count == 0) return query;
        var parsed = statuses.Select(status => ParseStatus<QuotationRequestStatus>(status)).ToArray();
        return query.Where(row => parsed.Contains(row.Status));
    }

    private static IOrderedQueryable<QuotationRequest> ApplyRequestSort(
        IQueryable<QuotationRequest> query, string sort) =>
        sort.StartsWith("-", StringComparison.Ordinal)
            ? sort["-".Length..] switch
            {
                "expiresAt" => query.OrderByDescending(row => row.ExpiresAt),
                "status" => query.OrderByDescending(row => row.Status),
                _ => query.OrderByDescending(row => row.CreatedAt),
            }
            : sort switch
            {
                "expiresAt" => query.OrderBy(row => row.ExpiresAt),
                "status" => query.OrderBy(row => row.Status),
                _ => query.OrderBy(row => row.CreatedAt),
            };

    private static TEnum ParseStatus<TEnum>(string value) where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(value, true, out var parsed)
            ? parsed
            : throw new SouqSmart.Domain.Exceptions.BusinessRuleException(
                SouqSmart.Domain.Localization.ErrorCodes.InvalidFilter);
}
