using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A platform commission rule (`commission_rules`). S5 only reads it: no route writes one, and no
/// rate is hardcoded anywhere — OD-01/OD-02 stay configuration and owner decisions.
/// </summary>
public sealed class CommissionRule : AuditableEntity
{
    private CommissionRule()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string NameAr { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    /// <summary>Fraction of the line total, e.g. `0.0500` = 5%. Never guessed in code.</summary>
    public decimal Rate { get; private set; }

    public CommissionRuleStatus Status { get; private set; } = CommissionRuleStatus.Draft;

    public DateTimeOffset EffectiveFrom { get; private set; }

    public DateTimeOffset? EffectiveTo { get; private set; }

    public static CommissionRule Create(
        string code,
        string nameAr,
        string nameEn,
        decimal rate,
        DateTimeOffset effectiveFrom,
        DateTimeOffset? effectiveTo,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(code)
            || string.IsNullOrWhiteSpace(nameAr)
            || string.IsNullOrWhiteSpace(nameEn)
            || rate < 0 || rate > 1
            || (effectiveTo is { } end && end <= effectiveFrom))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new CommissionRule
        {
            Code = code.Trim().ToLowerInvariant(),
            NameAr = nameAr.Trim(),
            NameEn = nameEn.Trim(),
            Rate = decimal.Round(rate, 4, MidpointRounding.AwayFromZero),
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            CreatedAt = now,
        };
    }

    public void Activate(DateTimeOffset now)
    {
        if (Status != CommissionRuleStatus.Draft)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = CommissionRuleStatus.Active;
        MarkUpdated(now);
    }
}
