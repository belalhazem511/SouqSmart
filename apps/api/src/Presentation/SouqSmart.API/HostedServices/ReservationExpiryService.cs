using MediatR;
using Microsoft.Extensions.Options;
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
/// A failure is logged and the loop continues; stock is never left locked by a failed pass.
/// </summary>
public sealed class ReservationExpiryService(
    IServiceScopeFactory scopeFactory,
    IOptions<ReservationExpiryOptions> options,
    ILogger<ReservationExpiryService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        if (!settings.Enabled)
        {
            logger.LogInformation("Reservation expiry sweep is disabled by configuration.");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Clamp(settings.SweepSeconds, 5, 3600));

        using var timer = new PeriodicTimer(interval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();

                var released = await sender.Send(
                    new ExpireReservationsCommand(Math.Clamp(settings.BatchSize, 1, 5000)),
                    stoppingToken);

                if (released > 0)
                {
                    logger.LogInformation("Released {Count} expired reservations.", released);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // Never let one bad pass stop the job: the next pass retries the same predicate.
                logger.LogError(exception, "The reservation expiry sweep failed; retrying next tick.");
            }

            if (!await timer.WaitForNextTickAsync(stoppingToken))
            {
                break;
            }
        }
    }
}
