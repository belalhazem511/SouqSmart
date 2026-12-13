using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Features.Finance;

namespace SouqSmart.Infrastructure.Security;

/// <summary>
/// Provider-neutral webhook verification (OD-03 still open). The secret is read from configuration
/// under `Payments:Webhook:Secret`, never hardcoded, committed or logged. A provider slug that is not
/// in `Payments:Webhook:Providers` is refused exactly like a bad signature, so a caller cannot probe
/// which providers exist.
/// </summary>
public sealed class HmacPaymentWebhookVerifier(IConfiguration configuration) : IPaymentWebhookVerifier
{
    public WebhookVerification Verify(
        string provider, string? signature, string? timestamp, string body, DateTimeOffset now)
    {
        var configured = configuration.GetSection("Payments:Webhook:Providers")
            .GetChildren()
            .Select(child => child.Value)
            .OfType<string>()
            .ToArray();
        if (!configured.Contains(provider, StringComparer.OrdinalIgnoreCase)) return WebhookVerification.Rejected;

        var secret = configuration["Payments:Webhook:Secret"];
        if (string.IsNullOrWhiteSpace(secret)) return WebhookVerification.Rejected;

        if (string.IsNullOrWhiteSpace(signature) || string.IsNullOrWhiteSpace(timestamp))
        {
            return WebhookVerification.Rejected;
        }

        if (!long.TryParse(timestamp, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unixSeconds))
        {
            return WebhookVerification.Rejected;
        }

        var tolerance = int.TryParse(configuration["Payments:Webhook:ToleranceSeconds"], out var seconds) && seconds > 0
            ? seconds
            : 300;

        var skew = Math.Abs((now - DateTimeOffset.FromUnixTimeSeconds(unixSeconds)).TotalSeconds);
        if (skew > tolerance) return WebhookVerification.Rejected;

        var expected = Compute(secret, timestamp, body);

        byte[] provided;
        try
        {
            provided = Convert.FromHexString(signature);
        }
        catch (FormatException)
        {
            return WebhookVerification.Rejected;
        }

        if (provided.Length != expected.Length) return WebhookVerification.Rejected;

        return CryptographicOperations.FixedTimeEquals(provided, expected)
            ? WebhookVerification.Valid
            : WebhookVerification.Rejected;
    }

    public static byte[] Compute(string secret, string timestamp, string body) =>
        HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secret),
            Encoding.UTF8.GetBytes(timestamp + "." + body));
}
