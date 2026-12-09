using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Infrastructure.Security;

/// <summary>
/// The registered storage adapter until a provider is chosen (OD-25). It reports itself as
/// unconfigured, so the upload and read routes fail closed with `503 STORAGE_NOT_CONFIGURED`
/// instead of handing out a signed URL that no server can honour.
/// </summary>
public sealed class UnconfiguredFileStorage : IFileStorage
{
    public bool IsConfigured => false;

    public Task<SignedUploadTarget> CreateUploadTargetAsync(
        Guid fileAssetId,
        string mimeType,
        long sizeBytes,
        CancellationToken cancellationToken) =>
        throw new InvalidOperationException(
            "No file storage provider is configured. The route must check IsConfigured first.");
}
