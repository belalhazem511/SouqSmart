namespace SouqSmart.Application.Common.Models;

/// <summary>
/// Metadata-only reference to a private file asset. No storage key and no public URL are exposed
/// while storage is unconfigured (OD-25); downloading still goes through the owner-scoped file route.
/// </summary>
public sealed record DocumentRefDto(
    Guid Id,
    string Purpose,
    string FileName,
    string MimeType,
    string ScanStatus,
    DateTimeOffset CreatedAt);
