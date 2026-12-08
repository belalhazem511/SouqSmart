using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Infrastructure.Security;

/// <summary>
/// Session lifetimes from configuration (`Auth:SessionLifetimeHours`, `Auth:AbsoluteSessionLifetimeHours`).
/// Defaults match the Phase 2 contract: 7 days sliding, 30 days absolute.
/// </summary>
public sealed class SessionPolicy : ISessionPolicy
{
    public SessionPolicy(IConfiguration configuration)
    {
        SessionLifetime = TimeSpan.FromHours(ReadHours(configuration, "Auth:SessionLifetimeHours", 168));
        AbsoluteSessionLifetime = TimeSpan.FromHours(ReadHours(configuration, "Auth:AbsoluteSessionLifetimeHours", 720));
    }

    public TimeSpan SessionLifetime { get; }

    public TimeSpan AbsoluteSessionLifetime { get; }

    private static double ReadHours(IConfiguration configuration, string key, double fallback) =>
        double.TryParse(configuration[key], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var hours) && hours > 0
            ? hours
            : fallback;
}
