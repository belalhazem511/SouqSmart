using Microsoft.Extensions.Logging;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Security;

/// <summary>
/// S1 delivery adapter. The outbox and a real email provider are OD-37/S12 work, so this
/// adapter does not deliver mail. It logs only that a code was issued for a purpose —
/// never the code itself, unless an operator opts in for local development.
/// </summary>
public sealed class LoggingVerificationCodeSender(
    ILogger<LoggingVerificationCodeSender> logger,
    bool logCodes) : IVerificationCodeSender
{
    public Task SendAsync(string email, string code, VerificationPurpose purpose, CancellationToken cancellationToken)
    {
        if (logCodes)
        {
            logger.LogWarning("Development code delivery: {Purpose} code for {Email} is {Code}", purpose, email, code);
        }
        else
        {
            logger.LogInformation("Verification code issued for {Purpose}; delivery adapter is not configured", purpose);
        }

        return Task.CompletedTask;
    }
}
