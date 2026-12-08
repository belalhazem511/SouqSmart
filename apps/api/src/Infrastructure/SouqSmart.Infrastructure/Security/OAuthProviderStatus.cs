using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Features.Authentication;

namespace SouqSmart.Infrastructure.Security;

/// <summary>A provider is "configured" only when its client id is present (OD-37).</summary>
public sealed class OAuthProviderStatus(IConfiguration configuration) : IOAuthProviderStatus
{
    public bool IsGoogleConfigured => !string.IsNullOrWhiteSpace(configuration["Auth:Google:ClientId"]);
}
