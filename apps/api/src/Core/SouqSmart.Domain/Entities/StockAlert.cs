using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>“Tell me when it is back” (`stock_alerts`): exactly one contact, user or e-mail.</summary>
public sealed class StockAlert : AuditableEntity
{
    private StockAlert()
    {
    }

    public Guid SellerOfferId { get; private set; }

    public Guid? UserAccountId { get; private set; }

    public string? Email { get; private set; }

    public StockAlertStatus Status { get; private set; } = StockAlertStatus.Active;

    public DateTimeOffset? NotifiedAt { get; private set; }

    public static StockAlert Create(Guid sellerOfferId, Guid? userId, string? email, DateTimeOffset now)
    {
        var normalized = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

        if ((userId is null) == (normalized is null) || (normalized is { Length: > 320 }))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new StockAlert
        {
            SellerOfferId = sellerOfferId,
            UserAccountId = userId,
            Email = normalized,
            CreatedAt = now,
        };
    }

    public void Notify(DateTimeOffset now)
    {
        if (Status != StockAlertStatus.Active)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = StockAlertStatus.Notified;
        NotifiedAt = now;
        MarkUpdated(now);
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status != StockAlertStatus.Active)
        {
            return;
        }

        Status = StockAlertStatus.Cancelled;
        MarkUpdated(now);
    }
}
