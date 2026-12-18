using MediatR;
using Microsoft.Extensions.Options;
using SouqSmart.Application.Features.Consultations;

namespace SouqSmart.API.HostedServices;

public sealed class ConsultationExpiryOptions
{
    public const string SectionName = "Consultations:Expiry";

    public bool Enabled { get; set; } = true;

    public int SweepSeconds { get; set; } = 60;

    public int BatchSize { get; set; } = 200;

    /// <summary>Cap for the exponential backoff after consecutive failures.</summary>
    public int MaxBackoffSeconds { get; set; } = 900;
}

/// <summary>
/// Drives the consultation expiry pass through the real DI graph; the handler uses the database
/// clock and a conditional update, so concurrent sweeps and scheduling cannot both win.
/// </summary>
public sealed class ConsultationExpiryService(
    IServiceScopeFactory scopeFactory,
    IOptions<ConsultationExpiryOptions> options,
    ILogger<ConsultationExpiryService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Consultation expiry sweep is disabled by configuration.");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Clamp(settings.SweepSeconds, 5, 3600));
        var consecutiveFailures = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = interval;
            try
            {
                var result = await RunOnceAsync(stoppingToken);
                if (consecutiveFailures > 0)
                {
                    logger.LogInformation("Consultation expiry sweep recovered after {Count} failed runs.", consecutiveFailures);
                }

                consecutiveFailures = 0;
                if (result.Expired > 0 || result.Failures > 0)
                {
                    logger.LogInformation(
                        "Consultation expiry: {Expired} expired, {Failures} skipped.",
                        result.Expired,
                        result.Failures);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                consecutiveFailures++;
                var maxBackoff = Math.Clamp(settings.MaxBackoffSeconds, 5, 86400);
                var seconds = Math.Min(maxBackoff, interval.TotalSeconds * Math.Pow(2, Math.Min(consecutiveFailures - 1, 6)));
                delay = TimeSpan.FromSeconds(seconds);

                if (consecutiveFailures == 1 || consecutiveFailures % 10 == 0)
                {
                    logger.LogError(
                        exception,
                        "Consultation expiry sweep failed ({Failures} consecutive); retrying in {Delay}s.",
                        consecutiveFailures,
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

    /// <summary>One pass through the real DI graph; database tests call it directly.</summary>
    public async Task<ConsultationExpiryResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var batch = Math.Clamp(options.Value.BatchSize, 1, 5000);
        return await sender.Send(new ExpireConsultationsCommand(batch), cancellationToken);
    }
}
