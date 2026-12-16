using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;

namespace SouqSmart.Application.Features.Finance;

/// <summary>
/// Deletes idempotency records past their retention (24h). Each batch is one statement, so a crash
/// between batches leaves every earlier batch committed and no half-deleted batch behind; the next run
/// continues where the last one stopped.
/// </summary>
/**
 * The command behind the retention worker. It is not reachable over HTTP, so it carries the same
 * anonymous marker the scheduler-dispatched commands use; the worker is its only caller.
 */
public sealed record PurgeExpiredIdempotencyCommand(int BatchSize = 500, int MaxBatches = 10)
    : IAnonymousRequest, IRequest<int>;

public sealed class PurgeExpiredIdempotencyHandler(
    IFinanceStore finance,
    TimeProvider clock) : IRequestHandler<PurgeExpiredIdempotencyCommand, int>
{
    public async Task<int> Handle(PurgeExpiredIdempotencyCommand request, CancellationToken cancellationToken)
    {
        var batchSize = Math.Clamp(request.BatchSize, 1, 5000);
        var maxBatches = Math.Clamp(request.MaxBatches, 1, 100);
        var cutoff = clock.GetUtcNow().AddHours(-24);
        var deleted = 0;

        for (var batch = 0; batch < maxBatches; batch++)
        {
            var removed = await finance.DeleteExpiredIdempotencyBatchAsync(cutoff, batchSize, cancellationToken);
            deleted += removed;

            if (removed < batchSize) break;
        }

        return deleted;
    }
}
