namespace SouqSmart.Domain.Enums;

/// <summary>The §12 state machine. A publication request is not a customer rating.</summary>
public enum ProductReviewRequestStatus
{
    Pending,
    ChangesRequested,
    Approved,
    Rejected,
    Withdrawn,
}

/// <summary>The §13 state machine shared by brand and category requests.</summary>
public enum BrandRequestStatus
{
    Pending,
    Approved,
    Rejected,
    Withdrawn,
}

public enum CategoryRequestStatus
{
    Pending,
    Approved,
    Rejected,
    Withdrawn,
}

/// <summary>
/// The import job lifecycle. `Validated`/`Invalid` are what the preview reports; `PreviewReady`
/// is the state a confirm needs, `Confirmed` is terminal, `Expired` follows the 24 h window.
/// </summary>
public enum ImportJobStatus
{
    Uploaded,
    Validated,
    Invalid,
    PreviewReady,
    Confirmed,
    Failed,
    Expired,
}

/// <summary>INV-18: the answer is `Unknown` unless verified evidence exists.</summary>
public enum CompatibilityResult
{
    Compatible,
    Conditional,
    Incompatible,
    Unknown,
}

public enum CompatibilityEvidenceType
{
    ManufacturerSpec,
    Certificate,
    TestReport,
    Manual,
    Other,
}

public enum CompatibilityRuleStatus
{
    Draft,
    Published,
    Archived,
}
