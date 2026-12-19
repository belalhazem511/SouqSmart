using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Authentication;
using SouqSmart.Application.Features.Finance;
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
        services.AddScoped<ICompanyStore, CompanyStore>();
        services.AddScoped<ICatalogStore, CatalogStore>();
        services.AddScoped<ICatalogGovernanceStore, CatalogGovernanceStore>();
        services.AddScoped<IOffersStore, OffersStore>();
        services.AddScoped<IStockStore, StockStore>();
        services.AddScoped<ICartStore, CartStore>();
        services.AddScoped<IWishlistStore, WishlistStore>();
        services.AddScoped<IOrderStore, OrderStore>();
        services.AddScoped<IFinanceStore, FinanceStore>();
        services.AddScoped<IQuotationStore, QuotationStore>();
        services.AddScoped<IInstallationStore, InstallationStore>();
        services.AddScoped<IConsultationStore, ConsultationStore>();
        services.AddScoped<IAfterSalesStore, AfterSalesStore>();

        // OD-03 is open: the verifier is provider-neutral and reads its secret from configuration.
        services.AddSingleton<IPaymentWebhookVerifier, HmacPaymentWebhookVerifier>();
        services.AddSingleton<ICatalogSettings, Configuration.CatalogSettings>();
        services.AddSingleton<IQuotationSettings, Configuration.QuotationSettings>();
        services.AddSingleton<IInstallationSettings, Configuration.InstallationSettings>();
        services.AddSingleton<IConsultationSettings, Configuration.ConsultationSettings>();
        services.AddSingleton<IAfterSalesSettings, Configuration.AfterSalesSettings>();
        services.AddScoped<IFileAssetStore, FileAssetStore>();

        // No storage provider is chosen yet (OD-25): the routes fail closed while this is registered.
        services.AddSingleton<IFileStorage, UnconfiguredFileStorage>();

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
