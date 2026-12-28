using System.Globalization;
using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Files;

public sealed record FileAssetDto(
    Guid Id,
    string Purpose,
    string FileName,
    string MimeType,
    long SizeBytes,
    string ScanStatus,
    string Visibility,
    DateTimeOffset CreatedAt,
    string? Url,
    DateTimeOffset? UrlExpiresAt);

/// <summary>
/// Allowed MIME types and size caps per purpose. A type outside the list is `415`, a size above
/// the cap is `413`; neither is silently downgraded.
/// </summary>
internal static class FileRules
{
    private static readonly HashSet<string> ImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/webp",
    };

    private static readonly HashSet<string> DocumentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "application/pdf",
    };

    public static bool IsKnownPurpose(string purpose) => purpose is
        "ProductImage" or "CompanyDocument" or "TransferProof" or "ReturnEvidence" or "InstallationEvidence" or "ReviewMedia";

    public static bool MimeAllowed(string purpose, string mimeType) => purpose switch
    {
        "ProductImage" or "ReviewMedia" => ImageTypes.Contains(mimeType),
        "CompanyDocument" or "TransferProof" or "ReturnEvidence" or "InstallationEvidence" => DocumentTypes.Contains(mimeType),
        _ => false,
    };

    public static long MaxBytes(string purpose) => purpose switch
    {
        "ProductImage" => 8 * 1024 * 1024,
        "ReviewMedia" => 10 * 1024 * 1024,
        _ => 15 * 1024 * 1024,
    };

    public static FileAssetDto ToDto(FileAsset asset, string? url = null, DateTimeOffset? expiresAt = null) =>
        new(
            asset.Id,
            asset.Purpose,
            asset.FileName,
            asset.MimeType,
            asset.SizeBytes,
            asset.ScanStatus.ToString(),
            "Private",
            asset.CreatedAt,
            url,
            expiresAt);
}

/// <summary>
/// `POST /files/uploads` (accepted PA-55). No storage provider is chosen yet (OD-25), so the
/// route validates the request and then fails closed with `503 STORAGE_NOT_CONFIGURED` instead
/// of returning a target that cannot be used. Nothing is written.
/// </summary>
public sealed record DeclareUploadCommand(
    string Purpose,
    string FileName,
    string MimeType,
    long SizeBytes,
    string? Checksum) : IRequirePermission, IRequest<DeclareUploadResult>
{
    public string Permission => Permissions.FileUpload;
}

public sealed record DeclareUploadResult(
    Guid FileAssetId,
    string Url,
    string Method,
    DateTimeOffset ExpiresAt);

public sealed class DeclareUploadValidator : AbstractValidator<DeclareUploadCommand>
{
    public DeclareUploadValidator()
    {
        RuleFor(x => x.Purpose).Must(FileRules.IsKnownPurpose).WithMessage("purpose is not supported.");
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.MimeType).NotEmpty().MaximumLength(120);
        RuleFor(x => x.SizeBytes).GreaterThan(0);
    }
}

public sealed class DeclareUploadHandler(
    IFileAssetStore files,
    IFileStorage storage,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<DeclareUploadCommand, DeclareUploadResult>
{
    public async Task<DeclareUploadResult> Handle(DeclareUploadCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;

        if (!FileRules.MimeAllowed(request.Purpose, request.MimeType))
        {
            throw new BusinessRuleException(ErrorCodes.UnsupportedMediaType);
        }

        if (request.SizeBytes > FileRules.MaxBytes(request.Purpose))
        {
            throw new BusinessRuleException(ErrorCodes.PayloadTooLarge);
        }

        if (!storage.IsConfigured)
        {
            throw new BusinessRuleException(ErrorCodes.StorageNotConfigured);
        }

        var now = clock.UtcNow;
        var asset = FileAsset.Declare(caller.UserId, request.Purpose, request.FileName, request.MimeType,
            request.SizeBytes, now);

        await files.AddAsync(asset, cancellationToken);

        var target = await storage.CreateUploadTargetAsync(asset.Id, asset.MimeType, asset.SizeBytes, cancellationToken);

        asset.MarkUploaded($"pending/{asset.Id:N}", now);

        files.AddAudit(AuditLog.Record("FileUploadDeclared", nameof(FileAsset), asset.Id.ToString(), now, caller.UserId));
        await files.SaveChangesAsync(cancellationToken);

        return new DeclareUploadResult(asset.Id, target.Url, target.Method, target.ExpiresAt);
    }
}

/// <summary>`POST /files/uploads/:id/complete`. Owner only; a foreign asset is `404`.</summary>
public sealed record CompleteUploadCommand(Guid FileAssetId, string? Checksum, long? SizeBytes)
    : IRequirePermission, IRequest<FileAssetDto>
{
    public string Permission => Permissions.FileUpload;
}

public sealed class CompleteUploadHandler(
    IFileAssetStore files,
    IFileStorage storage,
    ICallerContextAccessor callerAccessor,
    IClock clock)
    : IRequestHandler<CompleteUploadCommand, FileAssetDto>
{
    public async Task<FileAssetDto> Handle(CompleteUploadCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;

        var asset = await files.FindOwnedAsync(request.FileAssetId, caller.UserId, cancellationToken)
            ?? throw new NotFoundException();

        if (request.SizeBytes is not null && request.SizeBytes != asset.SizeBytes)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (asset.UploadedAt is not null)
        {
            return FileRules.ToDto(asset);
        }

        if (!storage.IsConfigured)
        {
            throw new BusinessRuleException(ErrorCodes.StorageNotConfigured);
        }

        asset.MarkUploaded($"assets/{asset.Id:N}", now);
        files.AddAudit(AuditLog.Record("FileUploadCompleted", nameof(FileAsset), asset.Id.ToString(),
            now, caller.UserId));
        await files.SaveChangesAsync(cancellationToken);

        return FileRules.ToDto(asset);
    }
}

/// <summary>
/// `GET /files/:id`. Ownership is re-checked on every call; the signed URL is never the
/// authorisation. Without storage there is no URL, so the route fails closed.
/// </summary>
public sealed record GetFileAssetQuery(Guid FileAssetId) : IRequirePermission, IRequest<FileAssetDto>
{
    public string Permission => Permissions.FileRead;
}

public sealed class GetFileAssetHandler(
    IFileAssetStore files,
    IFileStorage storage,
    ICallerContextAccessor callerAccessor) : IRequestHandler<GetFileAssetQuery, FileAssetDto>
{
    public async Task<FileAssetDto> Handle(GetFileAssetQuery request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;

        var asset = await files.FindOwnedAsync(request.FileAssetId, caller.UserId, cancellationToken)
            ?? throw new NotFoundException();

        if (!storage.IsConfigured)
        {
            throw new BusinessRuleException(ErrorCodes.StorageNotConfigured);
        }

        var target = await storage.CreateUploadTargetAsync(asset.Id, asset.MimeType, asset.SizeBytes, cancellationToken);

        return FileRules.ToDto(asset, target.Url, target.ExpiresAt);
    }
}
