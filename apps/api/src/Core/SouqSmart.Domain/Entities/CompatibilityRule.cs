using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// The authoritative compatibility statement (`compatibility_rules`). A rule is materialised into
/// <see cref="ProductCompatibility"/> only when it is published, and publishing needs verified
/// evidence (INV-18). Without evidence the answer is `Unknown`, never `Compatible`.
/// </summary>
public sealed class CompatibilityRule : AuditableEntity
{
    private CompatibilityRule()
    {
    }

    public Guid SourceProductId { get; private set; }

    public Guid TargetProductId { get; private set; }

    public CompatibilityResult Result { get; private set; } = CompatibilityResult.Unknown;

    public string? ConditionTextAr { get; private set; }

    public string? ConditionTextEn { get; private set; }

    public CompatibilityEvidenceType EvidenceType { get; private set; } = CompatibilityEvidenceType.ManufacturerSpec;

    public string EvidenceReference { get; private set; } = string.Empty;

    public Guid? EvidenceFileId { get; private set; }

    public Guid? VerifiedBy { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    public DateTimeOffset EffectiveFrom { get; private set; }

    public DateTimeOffset? EffectiveTo { get; private set; }

    public CompatibilityRuleStatus Status { get; private set; } = CompatibilityRuleStatus.Draft;

    public string? Notes { get; private set; }

    public static CompatibilityRule Draft(
        Guid sourceProductId,
        Guid targetProductId,
        CompatibilityResult result,
        string? conditionTextAr,
        string? conditionTextEn,
        CompatibilityEvidenceType evidenceType,
        string evidenceReference,
        Guid? evidenceFileId,
        DateTimeOffset effectiveFrom,
        DateTimeOffset? effectiveTo,
        string? notes,
        DateTimeOffset now)
    {
        if (sourceProductId == targetProductId)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new CompatibilityRule
        {
            SourceProductId = sourceProductId,
            TargetProductId = targetProductId,
            Result = result,
            ConditionTextAr = conditionTextAr,
            ConditionTextEn = conditionTextEn,
            EvidenceType = evidenceType,
            EvidenceReference = evidenceReference.Trim(),
            EvidenceFileId = evidenceFileId,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            Notes = notes,
            Status = CompatibilityRuleStatus.Draft,
            CreatedAt = now,
        };
    }

    /// <summary>
    /// `Draft → Published`. Refused without a verifier, a verification time, an evidence
    /// reference, and both condition texts for a `Conditional` answer (INV-18).
    /// </summary>
    public void Publish(Guid verifierId, DateTimeOffset now)
    {
        if (Status != CompatibilityRuleStatus.Draft)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (string.IsNullOrWhiteSpace(EvidenceReference)
            || (Result == CompatibilityResult.Conditional
                && (string.IsNullOrWhiteSpace(ConditionTextAr) || string.IsNullOrWhiteSpace(ConditionTextEn))))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        Status = CompatibilityRuleStatus.Published;
        VerifiedBy = verifierId;
        VerifiedAt = now;
        MarkUpdated(now);
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status != CompatibilityRuleStatus.Published)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = CompatibilityRuleStatus.Archived;
        EffectiveTo ??= now;
        MarkUpdated(now);
    }
}
