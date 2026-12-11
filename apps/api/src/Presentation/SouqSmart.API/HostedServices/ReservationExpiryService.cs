using MediatR;
using Microsoft.Extensions.Options;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Catalog.Offers;

namespace SouqSmart.API.HostedServices;

/// <summary>Configuration of the reservation expiry sweep.</summary>
public sealed class ReservationExpiryOptions
{
    public const string SectionName = "Reservations:Expiry";

    public bool Enabled { get; set; } = true;

    /// <summary>How often the worker looks for due holds.</summary>
    public int SweepSeconds { get; set; } = 30;

    /// <summary>How many holds one pass claims.</summary>
    public int BatchSize { get; set; } = 200;
}

/// <summary>
/// The reservation expiry job of Phase 3 (A-8). Each pass releases only holds that are still
/// `Active` and past `ExpiresAt`, so a crashed or delayed pass releases nothing twice and nothing
/// stays locked forever: the next pass sees the same condition.
///
/// A failed pass backs off (30 s → 60 s → 120 s, capped at 5 minutes) and logs once per failure
/// streak, never once per tick. A single bad reservation is logged with its id and skipped, so the
/// rest of the batch still settles. The host never crashes on a failed pass.
/// </summary>
public sealed class ReservationExpiryService(
    IServiceScopeFactory scopeFactory,
    IOptions<ReservationExpiryOptions> options,
    ILogger<ReservationExpiryService> logger) : BackgroundService
{
    private static readonly TimeSpan LowestInterval = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan HighestBackoff = TimeSpan.FromMinutes(5);

    /// <summary>Reservations already reported as failing, so a stuck row logs once, not every tick.</summary>
    private readonly HashSet<Guid> _reportedFailures = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        if (!settings.Enabled)
        {
            logger.LogInformation("Reservation expiry sweep is disabled by configuration.");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Clamp(settings.SweepSeconds, 5, 3600));
        var delay = interval;
        var failedStreak = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = await RunOnceAsync(stoppingToken);

                if (failedStreak > 0)
                {
                    logger.LogInformation(
                        "Reservation expiry sweep recovered after {FailedTicks} failed ticks.", failedStreak);
                    failedStreak = 0;
                }

                delay = interval;

                if (result.Released > 0)
                {
                    logger.LogInformation("Released {Count} expired reservations.", result.Released);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                failedStreak++;
                delay = Backoff(interval, failedStreak);

                // One line per streak: the tick that broke it carries the detail, the rest only
                // back off. The next success resets the streak and the log says so.
                if (failedStreak == 1)
                {
                    logger.LogError(
                        exception,
                        "The reservation expiry sweep failed; backing off up to {BackoffSeconds}s.",
                        (int)delay.TotalSeconds);
                }
            }

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>
    /// Runs exactly one pass — the entry point the loop uses. Public so an integration test can run
    /// the real path through the DI container with a controllable clock.
    /// </summary>
    public async Task<ExpirySweepResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var batchSize = Math.Clamp(options.Value.BatchSize, 1, 5000);

        // The command is an internal worker request: it has no session caller, and no controller
        // accepts or dispatches it. See IInternalSystemRequest.
        var result = await sender.Send(new ExpireReservationsCommand(batchSize), cancellationToken);

        foreach (var reservationId in result.FailedReservationIds)
        {
            if (_reportedFailures.Add(reservationId))
            {
                logger.LogWarning(
                    "Reservation {ReservationId} could not be expired; it stays active and the next pass retries it.",
                    reservationId);
            }
        }

        if (_reportedFailures.Count > 0)
        {
            var recovered = _reportedFailures
                .Where(id => !result.FailedReservationIds.Contains(id))
                .ToArray();

            foreach (var id in recovered)
            {
                _reportedFailures.Remove(id);
            }
        }

        return result;
    }

    private static TimeSpan Backoff(TimeSpan interval, int failedStreak)
    {
        var seconds = Math.Min(
            HighestBackoff.TotalSeconds,
            interval.TotalSeconds * Math.Pow(2, failedStreak));

        return TimeSpan.FromSeconds(Math.Max(LowestInterval.TotalSeconds, seconds));
    }
}
