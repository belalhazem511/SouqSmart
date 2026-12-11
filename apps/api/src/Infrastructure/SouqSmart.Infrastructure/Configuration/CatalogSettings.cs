using System.Globalization;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Infrastructure.Configuration;

/// <summary>
/// Import limits are configuration, never literals in a handler: a row cap that a deployment
/// cannot change would be business policy hiding in code.
/// </summary>
public sealed class CatalogSettings(IConfiguration configuration) : ICatalogSettings
{
    public int ImportMaxRows { get; } =
        int.TryParse(configuration["Catalog:Import:MaxRows"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var rows)
        && rows > 0
            ? rows
            : 500;

    public TimeSpan ImportPreviewLifetime { get; } =
        int.TryParse(configuration["Catalog:Import:PreviewLifetimeHours"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var hours)
        && hours > 0
            ? TimeSpan.FromHours(hours)
            : TimeSpan.FromHours(24);
}
