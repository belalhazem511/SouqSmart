using MediatR;
using Microsoft.Extensions.Options;
using SouqSmart.Application.Features.Finance;

namespace SouqSmart.API.HostedServices;

public sealed class IdempotencyCleanupOptions
{
    public const string SectionName = "Maintenance:IdempotencyCleanup";

    public bool Enabled { get; set; } = true;

    public int SweepSeconds { get; set; } = 900;

    public int BatchSize { get; set; } = 500;

    /// <summary>Retention is fixed at 24h (INV: a key never replays after a day); kept for the log only.</summary>
    public int RetentionHours { get; set; } = 24;
}

/// <summary>
/// The retention job. It resolves the purge command through the real DI graph so the database tests can
/// call <see cref="RunOnceAsync"/> with a controllable clock and prove a double run and a crash mid-loop.
/// </summary>
public sealed class IdempotencyCleanupService(
    IServiceScopeFactory scopeFactory,
    IOptions<IdempotencyCleanupOptions> options,
    ILogger<IdempotencyCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Idempotency cleanup is disabled by configuration.");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Clamp(settings.SweepSeconds, 30, 86_400));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var removed = await RunOnceAsync(stoppingToken);
                if (removed > 0)
                {
                    logger.LogInformation(
                        "Removed {Count} idempotency records older than {Hours}h.", removed, settings.RetentionHours);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Idempotency cleanup failed.");
            }

            try { await Task.Delay(interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var batch = Math.Clamp(options.Value.BatchSize, 1, 5000);
        return await sender.Send(new PurgeExpiredIdempotencyCommand(batch), cancellationToken);
    }
}
