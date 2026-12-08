using Serilog;
using Serilog.Formatting.Compact;

namespace SouqSmart.API.Logging;

public static class LoggingExtensions
{
    public static void AddSouqSmartLogging(this WebApplicationBuilder builder)
    {
        Log.Logger = new LoggerConfiguration()
            .ReadFrom.Configuration(builder.Configuration)
            .Enrich.FromLogContext()
            .WriteTo.Console(new CompactJsonFormatter())
            .CreateLogger();

        builder.Host.UseSerilog();
    }
}
