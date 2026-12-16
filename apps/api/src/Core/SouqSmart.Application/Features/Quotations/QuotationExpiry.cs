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
/// </summary>
public sealed record ExpireQuotationsCommand(int BatchSize) : IInternalSystemRequest, IRequest<QuotationExpiryResult>;

public sealed class ExpireQuotationsHandler(
    IQuotationStore store,
    TimeProvider clock,
    ILogger<ExpireQuotationsHandler> logger) : IRequestHandler<ExpireQuotationsCommand, QuotationExpiryResult>
{
    public async Task<QuotationExpiryResult> Handle(ExpireQuotationsCommand request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var batch = Math.Clamp(request.BatchSize, 1, 5000);

        var offersExpired = 0;
        var requestsExpired = 0;
        var failures = 0;

        var dueOffers = await store.ListOffersDueForExpiryAsync(now, batch, cancellationToken);
        foreach (var offer in dueOffers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (await store.TryExpireOfferAsync(offer.Id, now, cancellationToken)) offersExpired++;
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

        var dueRequests = await store.ListRequestsDueForExpiryAsync(now, batch, cancellationToken);
        foreach (var due in dueRequests)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await using var transaction = await store.BeginTransactionAsync(cancellationToken);

                // Same row lock as accept and vendor writes (RACE-07): an accept and an expiry
                // cannot both win. Everything below is re-checked under the lock.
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
