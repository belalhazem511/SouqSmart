using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Configuration;

/// <summary>
/// Reads consultation feature gates and expiry windows from `Consultations:*`. Channels fail
/// closed unless enabled. A paid mode without an approved pricing policy answers `POLICY_TBD`
/// (OD-01); no amount is ever invented.
/// </summary>
public sealed class ConsultationSettings(IConfiguration configuration) : IConsultationSettings
{
    public bool IsChannelEnabled(ConsultationChannel channel) =>
        bool.TryParse(configuration[$"Consultations:Channels:{channel}"], out var enabled) && enabled;

    public bool PaidConsultationEnabled =>
        bool.TryParse(configuration["Consultations:Paid:Enabled"], out var enabled) && enabled;

    public bool PricingApproved =>
        bool.TryParse(configuration["Consultations:Paid:PricingApproved"], out var approved) && approved;

    public TimeSpan DuplicateWindow =>
        TimeSpan.FromSeconds(ReadInt("Consultations:DuplicateWindowSeconds", 300, 0, 86400));

    public TimeSpan ExpiryWindow =>
        TimeSpan.FromMinutes(ReadInt("Consultations:ExpiryWindowMinutes", 1440, 1, 525600));

    private int ReadInt(string key, int fallback, int min, int max)
    {
        var value = int.TryParse(configuration[key], out var parsed) ? parsed : fallback;
        return Math.Clamp(value, min, max);
    }
}
