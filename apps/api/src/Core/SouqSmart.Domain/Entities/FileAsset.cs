using SouqSmart.Domain.Enums;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// Private stored object (ADR-12). S1 creates the table; the upload routes arrive in S2.
/// Storage keys are internal and never returned to a client.
/// </summary>
public sealed class FileAsset : AuditableEntity
{
    private FileAsset()
    {
    }

    public Guid? OwnerUserId { get; private set; }

    public string Purpose { get; private set; } = null!;

    public string FileName { get; private set; } = null!;

    public string MimeType { get; private set; } = null!;

    public long SizeBytes { get; private set; }

    public string? Checksum { get; private set; }

    public string? StorageKey { get; private set; }

    public FileScanStatus ScanStatus { get; private set; } = FileScanStatus.Pending;

    public DateTimeOffset? UploadedAt { get; private set; }

    public static FileAsset Declare(
        Guid ownerUserId,
        string purpose,
        string fileName,
        string mimeType,
        long sizeBytes,
        DateTimeOffset now) => new()
    {
        OwnerUserId = ownerUserId,
        Purpose = purpose,
        FileName = fileName.Trim(),
        MimeType = mimeType.Trim().ToLowerInvariant(),
        SizeBytes = sizeBytes,
        CreatedAt = now,
    };

    public void MarkUploaded(string storageKey, DateTimeOffset now)
    {
        StorageKey = storageKey;
        UploadedAt = now;
        MarkUpdated(now);
    }
}
