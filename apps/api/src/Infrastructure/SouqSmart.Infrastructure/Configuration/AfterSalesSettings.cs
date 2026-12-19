using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Infrastructure.Configuration;

/// <summary>
/// Policy configuration for after-sales and support. Return window, review edit window and anti-spam
/// windows stay configurable because OD-04 (returns/warranty policy) is open; no handler hardcodes them.
/// </summary>
public sealed class AfterSalesSettings(IConfiguration configuration) : IAfterSalesSettings
{
    public int ReturnWindowDays => Read("AfterSales:ReturnWindowDays", 14, 0, 3650);
    public int ReviewEditWindowDays => Read("AfterSales:ReviewEditWindowDays", 30, 0, 3650);
    public int DuplicateTicketWindowSeconds => Read("AfterSales:DuplicateTicketWindowSeconds", 300, 0, 86400);
    public int DuplicateMessageWindowSeconds => Read("AfterSales:DuplicateMessageWindowSeconds", 2, 0, 3600);

    private int Read(string key, int fallback, int min, int max)
    {
        var value = int.TryParse(configuration[key], out var parsed) ? parsed : fallback;
        return Math.Clamp(value, min, max);
    }
}
