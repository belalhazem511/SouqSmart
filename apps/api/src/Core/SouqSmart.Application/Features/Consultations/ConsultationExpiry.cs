using MediatR;
using Microsoft.Extensions.Logging;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Features.Consultations;

public sealed record ConsultationExpiryResult(int Expired, int Failures);

/// <summary>
/// One expiry pass using the database clock inside each transaction. `TryExpireRequestAsync` is a
/// conditional update on `Requested` plus the age condition, so concurrent sweeps and concurrent
/// scheduling cannot both win and a retry changes nothing.
/// </summary>
public sealed record ExpireConsultationsCommand(int BatchSize) : IInternalSystemRequest, IRequest<ConsultationExpiryResult>;

public sealed class ExpireConsultationsHandler(
    IConsultationStore store,
    IConsultationSettings settings,
    ILogger<ExpireConsultationsHandler> logger) : IRequestHandler<ExpireConsultationsCommand, ConsultationExpiryResult>
{
    public async Task<ConsultationExpiryResult> Handle(ExpireConsultationsCommand request, CancellationToken cancellationToken)
    {
        var batch = Math.Clamp(request.BatchSize, 1, 5000);
        var expired = 0;
        var failures = 0;

        var now = await store.GetTransactionNowAsync(cancellationToken);
        var due = await store.ListDueForExpiryAsync(now - settings.ExpiryWindow, batch, cancellationToken);
        foreach (var candidate in due)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await using var transaction = await store.BeginTransactionAsync(cancellationToken);
                var dbNow = await store.GetTransactionNowAsync(cancellationToken);
                var cutoff = dbNow - settings.ExpiryWindow;
                if (await store.TryExpireRequestAsync(candidate.Id, cutoff, dbNow, cancellationToken))
                {
                    await store.AddAuditAsync(
                        AuditLog.Record(
                            "ConsultationExpired",
                            nameof(ConsultationRequest),
                            candidate.Id.ToString(),
                            dbNow,
                            actorRole: "System",
                            data: ConsultationJson.StatusData(ConsultationRequestStatus.Expired)),
                        cancellationToken);
                    await store.AddNotificationAsync(
                        Notification.Create(
                            candidate.CustomerUserId,
                            "ConsultationExpired",
                            "انتهت صلاحية طلب الاستشارة",
                            "Consultation request expired",
                            $"انتهت صلاحية طلب الاستشارة {candidate.RequestNumber}",
                            $"Consultation request {candidate.RequestNumber} expired.",
                            dbNow),
                        cancellationToken);
                    await store.SaveChangesAsync(cancellationToken);
                    expired++;
                }

                await transaction.CommitAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failures++;
                store.ClearChanges();
                logger.LogWarning(
                    "Consultation expiry skipped request {RequestId} ({ErrorType}); the rest of the batch continues.",
                    candidate.Id,
                    exception.GetType().Name);
            }
        }

        return new ConsultationExpiryResult(expired, failures);
    }
}
