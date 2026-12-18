using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Infrastructure.Configuration;

/// <summary>
/// Reads installation scheduling configuration from `Installations:*`. Slot capacity and working
/// hours are configuration because OD-36 (provider/admin operational policy) stays open.
/// </summary>
public sealed class InstallationSettings(IConfiguration configuration) : IInstallationSettings
{
    public int WorkingHoursStartUtc
    {
        get
        {
            var value = ReadInt("Installations:WorkingHoursStartUtc", 8);
            return Math.Clamp(value, 0, 23);
        }
    }

    public int WorkingHoursEndUtc
    {
        get
        {
            var value = ReadInt("Installations:WorkingHoursEndUtc", 20);
            return Math.Clamp(value, 1, 24);
        }
    }

    public int SlotCapacityPerWindow
    {
        get
        {
            var value = ReadInt("Installations:SlotCapacityPerWindow", 1);
            return Math.Clamp(value, 1, 1000);
        }
    }

    public int DuplicateRescheduleWindowSeconds
    {
        get
        {
            var value = ReadInt("Installations:DuplicateRescheduleWindowSeconds", 60);
            return Math.Clamp(value, 0, 86400);
        }
    }

    private int ReadInt(string key, int fallback) =>
        int.TryParse(configuration[key], out var value) ? value : fallback;
}
