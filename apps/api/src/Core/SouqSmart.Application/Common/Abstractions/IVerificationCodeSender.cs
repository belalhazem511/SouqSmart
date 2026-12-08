using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>
/// Delivers a one-time code. S1 ships a logging adapter: the outbox and a real provider
/// are OD-37/S12 work. The interface exists so the handler never depends on transport.
/// </summary>
public interface IVerificationCodeSender
{
    Task SendAsync(string email, string code, VerificationPurpose purpose, CancellationToken cancellationToken);
}
