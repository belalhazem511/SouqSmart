using System.Globalization;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Features.Finance;
using SouqSmart.Infrastructure.Security;

namespace SouqSmart.Tests.S11;

/// <summary>
/// Webhook timestamp tolerance (S11 hardening part 6, Step 1d). The signed timestamp is an
/// integer count of unix seconds, so one "tick" here is one second, not one microsecond. The
/// rule is `abs(now - timestamp) &lt;= tolerance`: the exact boundary is accepted and one second
/// past it is refused, on both sides of the clock.
/// </summary>
public sealed class WebhookToleranceBoundaryTests
{
    private const string Secret = "unit-webhook-secret";
    private const string Provider = "test";
    private const string Body = """{"eventId":"evt-boundary","type":"payment.captured"}""";

    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    private static IPaymentWebhookVerifier Verifier(int toleranceSeconds) =>
        new HmacPaymentWebhookVerifier(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Payments:Webhook:Secret"] = Secret,
                ["Payments:Webhook:Providers:0"] = Provider,
                ["Payments:Webhook:ToleranceSeconds"] = toleranceSeconds.ToString(CultureInfo.InvariantCulture),
            })
            .Build());

    private static string Sign(string timestamp) =>
        Convert.ToHexString(HmacPaymentWebhookVerifier.Compute(Secret, timestamp, Body)).ToLowerInvariant();

    private static WebhookVerification VerifyAt(IPaymentWebhookVerifier verifier, DateTimeOffset timestamp) =>
        verifier.Verify(Provider, Sign(timestamp.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
            timestamp.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), Body, Now);

    [Fact]
    public void Webhook_timestamp_is_accepted_at_the_exact_tolerance_and_refused_one_second_past_it()
    {
        var verifier = Verifier(300);

        VerifyAt(verifier, Now).Should().Be(WebhookVerification.Valid);
        VerifyAt(verifier, Now.AddSeconds(300)).Should().Be(WebhookVerification.Valid,
            "skew equal to the tolerance is allowed (abs(now - timestamp) <= tolerance)");
        VerifyAt(verifier, Now.AddSeconds(-300)).Should().Be(WebhookVerification.Valid);
        VerifyAt(verifier, Now.AddSeconds(301)).Should().Be(WebhookVerification.Rejected,
            "one second past the tolerance is outside the window");
        VerifyAt(verifier, Now.AddSeconds(-301)).Should().Be(WebhookVerification.Rejected);
        VerifyAt(verifier, Now.AddSeconds(299)).Should().Be(WebhookVerification.Valid);
        VerifyAt(verifier, Now.AddSeconds(-299)).Should().Be(WebhookVerification.Valid);
    }

    [Fact]
    public void Webhook_tolerance_is_read_from_configuration_and_a_zero_value_falls_back_to_300()
    {
        VerifyAt(Verifier(60), Now.AddSeconds(61)).Should().Be(WebhookVerification.Rejected);
        VerifyAt(Verifier(60), Now.AddSeconds(60)).Should().Be(WebhookVerification.Valid);

        // A zero (or negative) configured value is not a "no window" switch: the documented
        // default of 300 seconds applies.
        VerifyAt(Verifier(0), Now.AddSeconds(300)).Should().Be(WebhookVerification.Valid);
        VerifyAt(Verifier(0), Now.AddSeconds(301)).Should().Be(WebhookVerification.Rejected);
    }

    [Fact]
    public void Timestamp_that_is_not_an_integer_or_a_signature_of_another_timestamp_is_refused()
    {
        var verifier = Verifier(300);
        var timestamp = Now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

        verifier.Verify(Provider, Sign(timestamp), timestamp + ".0", Body, Now).Should().Be(WebhookVerification.Rejected);
        verifier.Verify(Provider, Sign(timestamp), null, Body, Now).Should().Be(WebhookVerification.Rejected);
        verifier.Verify(Provider, Sign(Now.AddSeconds(-10).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
            timestamp, Body, Now).Should().Be(WebhookVerification.Rejected,
            "a signature made for another timestamp does not match");
    }
}
