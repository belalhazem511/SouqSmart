using System.Text.Json;
using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Catalog.Governance;

/// <summary>One import row as the client sends it. The validator below never trusts a value.</summary>
public sealed record ImportRowInput(
    int Row,
    string? NameAr,
    string? NameEn,
    string? ShortDescriptionAr,
    string? ShortDescriptionEn,
    string? DescriptionAr,
    string? DescriptionEn,
    Guid? BrandId,
    Guid? CategoryId,
    string? Sku,
    string? Barcode,
    IReadOnlyDictionary<string, string>? Attributes);

/// <summary>
/// `POST /vendor/products/import/preview`. With no storage provider (OD-25) the rows arrive in
/// the request; the same validator will run over parsed file rows when storage exists. A preview
/// never writes a product.
/// </summary>
public sealed record PreviewImportCommand(
    Guid FileAssetId,
    string Format,
    ImportRowInput[] Rows) : IRequirePermission, IRequest<ImportPreviewDto>
{
    public string Permission => Permissions.VendorCatalogWrite;
}

public sealed class PreviewImportValidator : AbstractValidator<PreviewImportCommand>
{
    private static readonly string[] Formats = ["Csv", "Xlsx"];

    public PreviewImportValidator()
    {
        RuleFor(x => x.FileAssetId).NotEmpty();
        RuleFor(x => x.Format).Must(value => Formats.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("format must be Csv or Xlsx.");
        RuleFor(x => x.Rows).NotNull();
    }
}

public sealed class PreviewImportHandler(
    ICatalogGovernanceStore store,
    ICatalogStore catalog,
    ICompanyStore companies,
    IFileAssetStore files,
    ICatalogSettings settings,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<PreviewImportCommand, ImportPreviewDto>
{
    internal const int MaximumErrors = 500;

    internal const int MaximumSamples = 20;

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ImportPreviewDto> Handle(
        PreviewImportCommand request,
        CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var company = await GovernanceSupport.RequireCompanyAsync(
            callerAccessor, companies, cancellationToken, forWriting: true);
        var now = clock.UtcNow;

        if (request.Rows.Length > settings.ImportMaxRows)
        {
            // A row cap is configuration, not a literal in the handler.
            throw new BusinessRuleException(ErrorCodes.PayloadTooLarge);
        }

        if (await files.FindOwnedAsync(request.FileAssetId, caller.UserId, cancellationToken) is null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var job = await store.FindImportJobByFileAsync(company.Id, request.FileAssetId, cancellationToken);

        if (job is { Status: ImportJobStatus.Confirmed })
        {
            throw new BusinessRuleException(ErrorCodes.Conflict);
        }

        var result = await ImportValidator.ValidateAsync(store, catalog, request.Rows, cancellationToken);
        var truncated = result.Errors.Count > MaximumErrors;
        var storedErrors = result.Errors.Take(MaximumErrors).ToArray();

        var summary = JsonSerializer.Serialize(new StoredSummary(result.ValidRows, storedErrors), JsonOptions);

        if (job is null)
        {
            job = ProductImportJob.Upload(
                company.Id,
                caller.UserId,
                request.FileAssetId,
                request.Format.ToLowerInvariant() == "xlsx" ? "Xlsx" : "Csv",
                now,
                settings.ImportPreviewLifetime);

            await store.AddImportJobAsync(job, cancellationToken);
        }

        job.RecordPreview(result.TotalRows, result.ValidRows.Count, result.Errors.Count, summary, now);

        store.AddAudit(AuditLog.Record(
            "ProductImportPreviewed", nameof(ProductImportJob), job.Id.ToString(), now, caller.UserId));
        await store.SaveChangesAsync(cancellationToken);

        return new ImportPreviewDto(
            job.Id,
            job.Status == ImportJobStatus.Invalid ? "Invalid" : "Validated",
            result.TotalRows,
            result.ValidRows.Count,
            result.Errors.Count,
            storedErrors,
            truncated,
            result.ValidRows.Take(MaximumSamples)
                .Select(row => new ImportRowPreviewDto(
                    row.Row,
                    row.NameEn,
                    row.Sku,
                    result.CategoryNames.GetValueOrDefault(row.CategoryId ?? Guid.Empty),
                    Valid: true))
                .ToArray());
    }
}

/// <summary>
/// `POST /vendor/products/import/confirm`. Idempotent per job: a second call returns the same
/// `202` and imports nothing. Rows are applied one by one, so one failure never hides the rest.
/// </summary>
public sealed record ConfirmImportCommand(
    Guid JobId,
    bool SubmitForReview) : IRequirePermission, IRequest<ImportJobDto>
{
    public string Permission => Permissions.VendorCatalogWrite;
}

public sealed class ConfirmImportValidator : AbstractValidator<ConfirmImportCommand>
{
    public ConfirmImportValidator() => RuleFor(x => x.JobId).NotEmpty();
}

public sealed class ConfirmImportHandler(
    ICatalogGovernanceStore store,
    ICatalogStore catalog,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<ConfirmImportCommand, ImportJobDto>
{
    public async Task<ImportJobDto> Handle(ConfirmImportCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var company = await GovernanceSupport.RequireCompanyAsync(
            callerAccessor, companies, cancellationToken, forWriting: true);
        var now = clock.UtcNow;

        var job = await store.FindImportJobAsync(company.Id, request.JobId, cancellationToken)
            ?? throw new NotFoundException();

        if (job.Status == ImportJobStatus.Confirmed)
        {
            // The idempotent replay: same answer, no second import.
            return new ImportJobDto(job.Id, job.Status.ToString(), job.AppliedRows, job.FailedRows);
        }

        if (job.Status != ImportJobStatus.PreviewReady)
        {
            throw new BusinessRuleException(ErrorCodes.ImportValidationFailed);
        }

        if (job.IsExpired(now))
        {
            throw new BusinessRuleException(ErrorCodes.ImportValidationFailed);
        }

        var stored = JsonSerializer.Deserialize<StoredSummary>(job.ValidationSummary, PreviewImportHandler.JsonOptions)
            ?? new StoredSummary([], []);

        var applied = 0;
        var failed = 0;

        foreach (var row in stored.Rows)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(row.Sku)
                    || await store.SkuExistsAsync(row.Sku.Trim(), cancellationToken))
                {
                    failed++;
                    continue;
                }

                var category = await CreateVendorProductHandler.RequireVisibleCategoryAsync(
                    catalog, row.CategoryId!.Value, cancellationToken);

                var slug = await GovernanceSupport.UniqueSlugAsync(store, row.NameEn!, "product", cancellationToken);

                var product = Product.Create(
                    slug,
                    row.NameAr!,
                    row.NameEn!,
                    row.ShortDescriptionAr,
                    row.ShortDescriptionEn,
                    row.DescriptionAr,
                    row.DescriptionEn,
                    row.BrandId,
                    category.Id,
                    company.Id,
                    now);

                await store.AddProductAsync(product, cancellationToken);
                await store.AddVariantAsync(
                    ProductVariant.Create(
                        product.Id,
                        row.Sku!.Trim(),
                        row.NameEn!,
                        row.NameEn!,
                        row.Barcode,
                        row.Attributes,
                        null,
                        null,
                        null,
                        null,
                        isDefault: true,
                        now),
                    cancellationToken);

                if (request.SubmitForReview)
                {
                    var snapshot = ProductReviewSnapshot.Of(product);
                    await store.AddReviewAsync(
                        ProductReviewRequest.Submit(
                            product.Id,
                            caller.UserId,
                            company.Id,
                            revision: 1,
                            snapshot.ToJson(),
                            snapshot.Hash(),
                            now),
                        cancellationToken);
                }

                applied++;
            }
            catch (AppException)
            {
                // Per-row semantics: the row is reported as failed, the rest of the file still lands.
                failed++;
            }
        }

        job.Confirm(applied, failed, now);

        store.AddAudit(AuditLog.Record(
            "ProductImportConfirmed", nameof(ProductImportJob), job.Id.ToString(), now, caller.UserId,
            data: $"{{\"applied\":{applied},\"failed\":{failed}}}"));
        await store.SaveChangesAsync(cancellationToken);

        return new ImportJobDto(job.Id, job.Status.ToString(), applied, failed);
    }
}

internal sealed record StoredSummary(
    IReadOnlyList<ImportRowInput> Rows,
    IReadOnlyList<ImportRowErrorDto> Errors);

internal sealed record ImportValidationResult(
    int TotalRows,
    IReadOnlyList<ImportRowInput> ValidRows,
    IReadOnlyList<ImportRowErrorDto> Errors,
    IReadOnlyDictionary<Guid, string> CategoryNames);

/// <summary>
/// The one validator for import content. It runs on preview and its result is what confirm
/// applies, so a row that preview accepted is the only row confirm will write.
/// </summary>
internal static class ImportValidator
{
    public static async Task<ImportValidationResult> ValidateAsync(
        ICatalogGovernanceStore store,
        ICatalogStore catalog,
        IReadOnlyList<ImportRowInput> rows,
        CancellationToken cancellationToken)
    {
        var errors = new List<ImportRowErrorDto>();
        var valid = new List<ImportRowInput>();
        var categories = CatalogCategories.Visible(await catalog.ListCategoriesAsync(cancellationToken));
        var categoryNames = categories.Values.ToDictionary(category => category.Id, category => category.NameEn);
        var skus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var barcodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            var rowErrors = new List<ImportRowErrorDto>();

            void Fail(string column, string code, string messageEn, string messageAr) =>
                rowErrors.Add(new ImportRowErrorDto(row.Row, column, code, messageAr, messageEn));

            if (string.IsNullOrWhiteSpace(row.NameAr)) Fail("nameAr", "REQUIRED", "nameAr is required.", "الاسم العربي مطلوب.");
            if (string.IsNullOrWhiteSpace(row.NameEn)) Fail("nameEn", "REQUIRED", "nameEn is required.", "الاسم الإنجليزي مطلوب.");
            if (string.IsNullOrWhiteSpace(row.ShortDescriptionAr)) Fail("shortDescriptionAr", "REQUIRED", "shortDescriptionAr is required.", "الوصف القصير العربي مطلوب.");
            if (string.IsNullOrWhiteSpace(row.ShortDescriptionEn)) Fail("shortDescriptionEn", "REQUIRED", "shortDescriptionEn is required.", "الوصف القصير الإنجليزي مطلوب.");
            if (string.IsNullOrWhiteSpace(row.DescriptionAr)) Fail("descriptionAr", "REQUIRED", "descriptionAr is required.", "الوصف العربي مطلوب.");
            if (string.IsNullOrWhiteSpace(row.DescriptionEn)) Fail("descriptionEn", "REQUIRED", "descriptionEn is required.", "الوصف الإنجليزي مطلوب.");

            if (row.CategoryId is not { } categoryId || !categories.ContainsKey(categoryId))
            {
                Fail("categoryId", "UNKNOWN_CATEGORY", "The category is unknown or hidden.", "التصنيف غير معروف أو مخفي.");
            }

            if (row.BrandId is { } brandId
                && await catalog.FindBrandAsync(brandId.ToString(), cancellationToken) is null)
            {
                Fail("brandId", "UNKNOWN_BRAND", "The brand is unknown or archived.", "العلامة التجارية غير معروفة أو مؤرشفة.");
            }

            if (string.IsNullOrWhiteSpace(row.Sku))
            {
                Fail("sku", "REQUIRED", "sku is required.", "رمز SKU مطلوب.");
            }
            else if (!skus.Add(row.Sku.Trim()))
            {
                Fail("sku", nameof(ErrorCodes.SkuAlreadyExists), "The SKU repeats in this file.", "رمز SKU مكرر في الملف.");
            }
            else if (await store.SkuExistsAsync(row.Sku.Trim(), cancellationToken))
            {
                Fail("sku", nameof(ErrorCodes.SkuAlreadyExists), "The SKU already exists.", "رمز SKU موجود بالفعل.");
            }

            if (!string.IsNullOrWhiteSpace(row.Barcode))
            {
                if (!barcodes.Add(row.Barcode.Trim()))
                {
                    Fail("barcode", nameof(ErrorCodes.BarcodeAlreadyExists), "The barcode repeats in this file.", "الباركود مكرر في الملف.");
                }
                else if (await store.BarcodeExistsAsync(row.Barcode.Trim(), cancellationToken))
                {
                    Fail("barcode", nameof(ErrorCodes.BarcodeAlreadyExists), "The barcode already exists.", "الباركود موجود بالفعل.");
                }
            }

            if (rowErrors.Count == 0)
            {
                valid.Add(row);
            }
            else
            {
                errors.AddRange(rowErrors);
            }
        }

        return new ImportValidationResult(rows.Count, valid, errors, categoryNames);
    }
}
