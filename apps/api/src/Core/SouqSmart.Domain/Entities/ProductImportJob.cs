using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A validated bulk import (`product_import_jobs`, OD-29). The preview only writes this row; a
/// confirm applies it once, and a second confirm is a no-op (idempotent per job).
/// </summary>
public sealed class ProductImportJob : AuditableEntity
{
    private ProductImportJob()
    {
    }

    public Guid CompanyId { get; private set; }

    public Guid UploadedByUserId { get; private set; }

    public Guid FileAssetId { get; private set; }

    /// <summary>`Csv` or `Xlsx`; echoed back so a client can report what was imported.</summary>
    public string Format { get; private set; } = "Csv";

    public ImportJobStatus Status { get; private set; } = ImportJobStatus.Uploaded;

    public int TotalRows { get; private set; }

    public int ValidRows { get; private set; }

    public int ErrorRows { get; private set; }

    public int AppliedRows { get; private set; }

    public int FailedRows { get; private set; }

    /// <summary>Canonical JSON: the parsed rows and the per-row errors. Capped by configuration.</summary>
    public string ValidationSummary { get; private set; } = "{}";

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public static ProductImportJob Upload(
        Guid companyId,
        Guid uploadedByUserId,
        Guid fileAssetId,
        string format,
        DateTimeOffset now,
        TimeSpan lifetime) => new()
    {
        CompanyId = companyId,
        UploadedByUserId = uploadedByUserId,
        FileAssetId = fileAssetId,
        Format = format,
        Status = ImportJobStatus.Uploaded,
        ExpiresAt = now.Add(lifetime),
        CreatedAt = now,
    };

    public bool IsExpired(DateTimeOffset now) => Status != ImportJobStatus.Confirmed && now >= ExpiresAt;

    /// <summary>Records one preview. A valid preview becomes `PreviewReady`, an invalid one `Invalid`.</summary>
    public void RecordPreview(
        int totalRows,
        int validRows,
        int errorRows,
        string validationSummary,
        DateTimeOffset now)
    {
        if (Status is ImportJobStatus.Confirmed)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        TotalRows = totalRows;
        ValidRows = validRows;
        ErrorRows = errorRows;
        ValidationSummary = validationSummary;
        Status = errorRows == 0 ? ImportJobStatus.PreviewReady : ImportJobStatus.Invalid;
        MarkUpdated(now);
    }

    /// <summary>`PreviewReady → Confirmed`. A confirmed job is immutable; the caller checks it first.</summary>
    public void Confirm(int appliedRows, int failedRows, DateTimeOffset now)
    {
        if (Status != ImportJobStatus.PreviewReady)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = ImportJobStatus.Confirmed;
        AppliedRows = appliedRows;
        FailedRows = failedRows;
        ConfirmedAt = now;
        MarkUpdated(now);
    }

    public void MarkFailed(DateTimeOffset now)
    {
        if (Status == ImportJobStatus.Confirmed)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = ImportJobStatus.Failed;
        MarkUpdated(now);
    }
}
