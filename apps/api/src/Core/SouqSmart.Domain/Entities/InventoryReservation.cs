using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A hold on stock (`inventory_reservations`, OD-43, A-8). Creation is idempotent per key, release
/// and expiry are idempotent and compete on one conditional UPDATE, so an expiring hold and a
/// confirming one can never both win (RACE-11 / A-8).
/// </summary>
public sealed class InventoryReservation : AuditableEntity
{
    private InventoryReservation()
    {
    }

    public Guid InventoryId { get; private set; }

    public Guid SellerOfferId { get; private set; }

    public int Quantity { get; private set; }

    public ReservationStatus Status { get; private set; } = ReservationStatus.Active;

    public DateTimeOffset ExpiresAt { get; private set; }

    public string? IdempotencyKey { get; private set; }

    public DateTimeOffset? SettledAt { get; private set; }

    public bool IsActive => Status == ReservationStatus.Active;

    public static InventoryReservation Create(
        Guid inventoryId,
        Guid sellerOfferId,
        int quantity,
        TimeSpan timeToLive,
        string? idempotencyKey,
        DateTimeOffset now)
    {
        if (quantity <= 0 || timeToLive <= TimeSpan.Zero)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new InventoryReservation
        {
            InventoryId = inventoryId,
            SellerOfferId = sellerOfferId,
            Quantity = quantity,
            ExpiresAt = now.Add(timeToLive),
            IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
            CreatedAt = now,
        };
    }

    public bool IsExpired(DateTimeOffset now) => IsActive && now >= ExpiresAt;

    public void Confirm(DateTimeOffset now)
    {
        if (!IsActive)
        {
            // A second confirm, or a confirm after expiry, is a lost race, not a second hold.
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = ReservationStatus.Confirmed;
        SettledAt = now;
        MarkUpdated(now);
    }

    public void Release(DateTimeOffset now)
    {
        if (!IsActive)
        {
            return;
        }

        Status = ReservationStatus.Released;
        SettledAt = now;
        MarkUpdated(now);
    }

    public void Expire(DateTimeOffset now)
    {
        if (!IsActive)
        {
            return;
        }

        Status = ReservationStatus.Expired;
        SettledAt = now;
        MarkUpdated(now);
    }
}
