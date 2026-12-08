using Microsoft.Extensions.Diagnostics.HealthChecks;
using SouqSmart.Infrastructure.Persistence;

namespace SouqSmart.API.HealthChecks;

public class DatabaseHealthCheck(IServiceScopeFactory scopeFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<SouqSmartDbContext>();

            var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);

            return canConnect
                ? HealthCheckResult.Healthy("database connected")
                : HealthCheckResult.Unhealthy("database disconnected");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("database disconnected", exception);
        }
    }
}
