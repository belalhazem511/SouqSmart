using MediatR;
using Microsoft.Extensions.Logging;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Features.Quotations;

public sealed record QuotationExpiryResult(int OffersExpired, int RequestsExpired, int Failures);

/// <summary>
/// One expiry pass. Idempotent and crash-safe: every transition is a conditional update on the
/// current status and the time condition, so a second run (or a retry after a crash) changes
/// nothing, and one bad row is logged and skipped without stopping the rest of the batch.
/// Every time decision reads the database clock inside its own transaction, never the application
/// clock, so a worker on an instance with a skewed clock neither expires early nor expires late.
/// </summary>
public sealed record ExpireQuotationsCommand(int BatchSize) : IInternalSystemRequest, IRequest<QuotationExpiryResult>;

public sealed class ExpireQuotationsHandler(
    IQuotationStore store,
    ILogger<ExpireQuotationsHandler> logger) : IRequestHandler<ExpireQuotationsCommand, QuotationExpiryResult>
{
    public async Task<QuotationExpiryResult> Handle(ExpireQuotationsCommand request, CancellationToken cancellationToken)
    {
        var batch = Math.Clamp(request.BatchSize, 1, 5000);

        var offersExpired = 0;
        var requestsExpired = 0;
        var failures = 0;

        var dueOffers = await store.ListOffersDueForExpiryAsync(
            await store.GetTransactionNowAsync(cancellationToken), batch, cancellationToken);
        foreach (var offer in dueOffers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await using var transaction = await store.BeginTransactionAsync(cancellationToken);
                // The condition and the written timestamps use one time source: the database clock
                // of this transaction (PostgreSQL now(), fixed at transaction start).
                var now = await store.GetTransactionNowAsync(cancellationToken);
                if (await store.TryExpireOfferAsync(offer.Id, now, cancellationToken)) offersExpired++;
                await transaction.CommitAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failures++;
                // Only the row id and the exception type: no prices, no personal data.
                logger.LogWarning(
                    "Quotation expiry skipped offer {OfferId} ({ErrorType}); the rest of the batch continues.",
                    offer.Id,
                    exception.GetType().Name);
            }
        }

        var dueRequests = await store.ListRequestsDueForExpiryAsync(
            await store.GetTransactionNowAsync(cancellationToken), batch, cancellationToken);
        foreach (var due in dueRequests)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await using var transaction = await store.BeginTransactionAsync(cancellationToken);
                var now = await store.GetTransactionNowAsync(cancellationToken);

                // Same row lock as accept and vendor writes (RACE-07): an accept and an expiry
                // cannot both win. Everything below is re-checked under the lock with the same
                // database clock used by accept.
                var row = await store.LockRequestAsync(due.Id, cancellationToken);
                if (row is null
                    || row.Status is not (QuotationRequestStatus.Submitted or QuotationRequestStatus.Open
                        or QuotationRequestStatus.OffersReceived)
                    || now <= row.ExpiresAt)
                {
                    await transaction.CommitAsync(cancellationToken);
                    continue;
                }

                if (await store.TryExpireRequestAsync(row.Id, now, cancellationToken))
                {
                    await store.ExpireOpenOffersForRequestAsync(row.Id, now, cancellationToken);
                    requestsExpired++;
                }

                await transaction.CommitAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failures++;
                logger.LogWarning(
                    "Quotation expiry skipped request {RequestId} ({ErrorType}); the rest of the batch continues.",
                    due.Id,
                    exception.GetType().Name);
            }
        }

        return new QuotationExpiryResult(offersExpired, requestsExpired, failures);
    }
}
