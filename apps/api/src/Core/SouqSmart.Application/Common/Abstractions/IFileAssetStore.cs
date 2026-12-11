using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Common.Abstractions;

public interface IFileAssetStore
{
    Task AddAsync(FileAsset asset, CancellationToken cancellationToken);

    Task<FileAsset?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>An asset the caller owns. A foreign asset is `null`, so the route answers `404` (INV-02).</summary>
    Task<FileAsset?> FindOwnedAsync(Guid id, Guid ownerUserId, CancellationToken cancellationToken);

    /// <summary>True when the asset belongs to the company and its purpose is `CompanyDocument`.</summary>
    Task<bool> IsCompanyDocumentOfAsync(Guid fileAssetId, Guid companyId, CancellationToken cancellationToken);

    void AddAudit(AuditLog entry);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Signed-upload port (ADR-12). No provider is chosen yet (OD-25), so the registered adapter
/// fails closed and the upload routes answer `503 STORAGE_NOT_CONFIGURED`.
/// </summary>
public interface IFileStorage
{
    bool IsConfigured { get; }

    Task<SignedUploadTarget> CreateUploadTargetAsync(
        Guid fileAssetId,
        string mimeType,
        long sizeBytes,
        CancellationToken cancellationToken);
}

public sealed record SignedUploadTarget(string Url, string Method, IReadOnlyDictionary<string, string> Headers, DateTimeOffset ExpiresAt);
