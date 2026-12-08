using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Authentication;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Infrastructure.Security;

namespace SouqSmart.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = DatabaseConnection.Resolve(configuration);

        services.AddDbContext<SouqSmartDbContext>(options => options.UseNpgsql(connectionString));

        services.AddScoped<IIdentityStore, IdentityStore>();
        services.AddScoped<IAccountStore, AccountStore>();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ISessionTokenService, SessionTokenService>();
        services.AddSingleton<ITotpService, TotpService>();
        services.AddSingleton<ISessionPolicy, SessionPolicy>();
        services.AddSingleton<IOAuthProviderStatus, OAuthProviderStatus>();
        services.AddScoped<ISecretProtector, AesGcmSecretProtector>();

        var logCodes = bool.TryParse(configuration["Auth:LogVerificationCodes"], out var enabled) && enabled;

        services.AddSingleton<IVerificationCodeSender>(provider =>
            new LoggingVerificationCodeSender(
                provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<LoggingVerificationCodeSender>>(),
                logCodes));

        return services;
    }
}
