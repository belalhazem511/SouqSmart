using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// The read-optimised projection of a published <see cref="CompatibilityRule"/> (INV-19). Only the
/// projection writes it: there is no route that accepts a customer or vendor write.
/// </summary>
public sealed class ProductCompatibility : AuditableEntity
{
    private ProductCompatibility()
    {
    }

    public Guid ProductId { get; private set; }

    public Guid CompatibleWithProductId { get; private set; }

    public CompatibilityResult Result { get; private set; } = CompatibilityResult.Unknown;

    public Guid? CompatibilityRuleId { get; private set; }

    public string? EvidenceSummaryAr { get; private set; }

    public string? EvidenceSummaryEn { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    /// <summary>Materialises a published rule for its source product. Refuses an unpublished rule.</summary>
    public static ProductCompatibility From(CompatibilityRule rule, string? summaryAr, string? summaryEn, DateTimeOffset now)
    {
        if (rule.Status != CompatibilityRuleStatus.Published)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        return new ProductCompatibility
        {
            ProductId = rule.SourceProductId,
            CompatibleWithProductId = rule.TargetProductId,
            Result = rule.Result,
            CompatibilityRuleId = rule.Id,
            EvidenceSummaryAr = summaryAr,
            EvidenceSummaryEn = summaryEn,
            VerifiedAt = rule.VerifiedAt,
            CreatedAt = now,
        };
    }
}
