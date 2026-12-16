using MediatR;
using Microsoft.Extensions.Options;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Orders;

namespace SouqSmart.API.HostedServices;

public sealed class PaymentWindowExpiryOptions
{
    public const string SectionName = "Orders:PaymentWindowExpiry";

    public bool Enabled { get; set; } = true;

    public int SweepSeconds { get; set; } = 60;

    public int BatchSize { get; set; } = 200;
}

public sealed class PaymentWindowExpiryService(
    IServiceScopeFactory scopeFactory,
    IOptions<PaymentWindowExpiryOptions> options,
    ILogger<PaymentWindowExpiryService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Payment window expiry sweep is disabled by configuration.");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Clamp(settings.SweepSeconds, 5, 3600));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var cancelled = await RunOnceAsync(stoppingToken);
                if (cancelled > 0)
                {
                    logger.LogInformation("Cancelled {Count} unpaid orders past the payment window.", cancelled);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Payment window expiry sweep failed.");
            }

            try { await Task.Delay(interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    /// <summary>
        /// One sweep through the real DI graph (MediatR pipeline, EF order and stock stores). The loop
        /// calls it; the database tests call it directly with a controllable clock.
        /// </summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var batch = Math.Clamp(options.Value.BatchSize, 1, 5000);
        return await sender.Send(new ExpireUnpaidOrdersCommand(batch), cancellationToken);
    }
}