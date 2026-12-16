using MediatR;
using Microsoft.Extensions.Options;
using SouqSmart.Application.Features.Quotations;

namespace SouqSmart.API.HostedServices;

public sealed class QuotationExpiryOptions
{
    public const string SectionName = "Quotations:Expiry";

    public bool Enabled { get; set; } = true;

    public int SweepSeconds { get; set; } = 60;

    public int BatchSize { get; set; } = 200;

    /// <summary>Cap for the exponential backoff after consecutive failures.</summary>
    public int MaxBackoffSeconds { get; set; } = 900;
}

/// <summary>
/// Drives the quotation expiry pass through the real DI graph. Failures back off exponentially
/// and the log is only written on the first failure of a run and every tenth after that, so a
/// broken sweep never floods the log.
/// </summary>
public sealed class QuotationExpiryService(
    IServiceScopeFactory scopeFactory,
    IOptions<QuotationExpiryOptions> options,
    ILogger<QuotationExpiryService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Quotation expiry sweep is disabled by configuration.");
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
                    logger.LogInformation("Quotation expiry sweep recovered after {Count} failed runs.", consecutiveFailures);
                }

                consecutiveFailures = 0;
                if (result.OffersExpired > 0 || result.RequestsExpired > 0)
                {
                    logger.LogInformation(
                        "Quotation expiry: {Offers} offers, {Requests} requests.",
                        result.OffersExpired,
                        result.RequestsExpired);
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
                        "Quotation expiry sweep failed ({Failures} consecutive); retrying in {Delay}s.",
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

    /// <summary>One pass through the real DI graph; database tests call it directly with a controllable clock.</summary>
    public async Task<QuotationExpiryResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var batch = Math.Clamp(options.Value.BatchSize, 1, 5000);
        return await sender.Send(new ExpireQuotationsCommand(batch), cancellationToken);
    }
}
