using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Infrastructure.Security;

/// <summary>
/// Session lifetime from configuration (`Auth:SessionLifetimeHours`). Defaults to 7 days.
/// Sessions are absolute, not sliding: a request never extends one.
/// </summary>
public sealed class SessionPolicy : ISessionPolicy
{
    public SessionPolicy(IConfiguration configuration)
    {
        SessionLifetime = TimeSpan.FromHours(ReadHours(configuration, "Auth:SessionLifetimeHours", 168));
    }

    public TimeSpan SessionLifetime { get; }

    private static double ReadHours(IConfiguration configuration, string key, double fallback) =>
        double.TryParse(configuration[key], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var hours) && hours > 0
            ? hours
            : fallback;
}
