using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Governance;

namespace SouqSmart.API.Controllers;

/// <summary>
/// The vendor catalog routes. The company is the session membership only (A-6/INV-03), so no
/// route or body carries a company id.
/// </summary>
[ApiController]
[Authorize]
[EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
[Route("api/v1/vendor/products")]
public sealed class VendorProductsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PaginatedResponse<VendorProductDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResponse<VendorProductDto>>> List(
        [FromQuery] string[]? status,
        [FromQuery] string[]? reviewStatus,
        [FromQuery] Guid? categoryId,
        [FromQuery] Guid? brandId,
        [FromQuery] string? q,
        [FromQuery] string sort = "updatedAt",
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListVendorProductsQuery(
                status ?? [],
                reviewStatus ?? [],
                categoryId,
                brandId,
                q,
                sort,
                pageIndex,
                pageSize),
            cancellationToken));

    /// <summary>A new product is always a draft; only a review can publish it.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(VendorProductDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<VendorProductDto>> Create(
        CreateVendorProductRequest request,
        CancellationToken cancellationToken)
    {
        var product = await mediator.Send(
            new CreateVendorProductCommand(
                request.NameAr,
                request.NameEn,
                request.ShortDescriptionAr,
                request.ShortDescriptionEn,
                request.DescriptionAr,
                request.DescriptionEn,
                request.BrandId,
                request.CategoryId,
                (request.Variants ?? [])
                .Select(variant => new VendorVariantInput(
                    variant.Sku,
                    variant.Barcode,
                    variant.NameAr,
                    variant.NameEn,
                    variant.IsDefault,
                    variant.Attributes,
                    variant.Price,
                    variant.CompareAtPrice,
                    variant.MinOrderQuantity,
                    variant.InitialQuantity))
                .ToArray(),
                (request.Media ?? [])
                .Select(media => new VendorMediaInput(media.FileAssetId, media.AltAr, media.AltEn, media.IsPrimary))
                .ToArray(),
                request.SubmitForReview ?? false),
            cancellationToken);

        return Created($"/api/v1/vendor/products/{product.Id}", product);
    }

    [HttpPatch("{id:guid}")]
    [ProducesResponseType(typeof(VendorProductDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<VendorProductDto>> Update(
        Guid id,
        UpdateVendorProductRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new UpdateVendorProductCommand(
                id,
                request.NameAr,
                request.NameEn,
                request.ShortDescriptionAr,
                request.ShortDescriptionEn,
                request.DescriptionAr,
                request.DescriptionEn,
                request.BrandId,
                request.CategoryId,
                request.SubmitForReview ?? false,
                OfferWrites(request)),
            cancellationToken));

    /// <summary>
    /// The offer fields of the body, one write per variant. A top-level price applies to the
    /// default variant; a variant entry with an id applies to that variant.
    /// </summary>
    private static IReadOnlyList<VendorOfferWrite>? OfferWrites(UpdateVendorProductRequest request)
    {
        var writes = new List<VendorOfferWrite>();

        if (request.Price is not null)
        {
            writes.Add(new VendorOfferWrite(
                null, request.Price, request.CompareAtPrice, null, request.InitialQuantity));
        }

        foreach (var variant in request.Variants ?? [])
        {
            if (variant.Price is null
                && variant.CompareAtPrice is null
                && variant.MinOrderQuantity is null
                && variant.InitialQuantity is null)
            {
                continue;
            }

            writes.Add(new VendorOfferWrite(
                variant.Id, variant.Price, variant.CompareAtPrice, variant.MinOrderQuantity, variant.InitialQuantity));
        }

        return writes.Count == 0 ? null : writes;
    }

    [HttpPost("import/preview")]
    [ProducesResponseType(typeof(ImportPreviewDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ImportPreviewDto>> PreviewImport(
        PreviewImportRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(
            new PreviewImportCommand(
                request.FileAssetId,
                request.Format,
                (request.Rows ?? []).Select(row => new ImportRowInput(
                    row.Row,
                    row.NameAr,
                    row.NameEn,
                    row.ShortDescriptionAr,
                    row.ShortDescriptionEn,
                    row.DescriptionAr,
                    row.DescriptionEn,
                    row.BrandId,
                    row.CategoryId,
                    row.Sku,
                    row.Barcode,
                    row.Attributes)).ToArray()),
            cancellationToken));

    [HttpPost("import/confirm")]
    [ProducesResponseType(typeof(ImportJobDto), StatusCodes.Status202Accepted)]
    public async Task<ActionResult<ImportJobDto>> ConfirmImport(
        ConfirmImportRequest request,
        CancellationToken cancellationToken) =>
        Accepted(await mediator.Send(
            new ConfirmImportCommand(request.JobId, request.SubmitForReview ?? true),
            cancellationToken));
}

public sealed record CreateVendorProductRequest(
    string NameAr,
    string NameEn,
    string? ShortDescriptionAr,
    string? ShortDescriptionEn,
    string? DescriptionAr,
    string? DescriptionEn,
    Guid? BrandId,
    Guid CategoryId,
    CreateVendorVariantRequest[]? Variants,
    CreateVendorMediaRequest[]? Media,
    bool? SubmitForReview);

public sealed record CreateVendorVariantRequest(
    string Sku,
    string? Barcode,
    string? NameAr,
    string? NameEn,
    bool IsDefault,
    IReadOnlyDictionary<string, string>? Attributes,
    decimal? Price,
    decimal? CompareAtPrice,
    int? MinOrderQuantity,
    int? InitialQuantity);

public sealed record CreateVendorMediaRequest(Guid FileAssetId, string? AltAr, string? AltEn, bool IsPrimary);

public sealed record UpdateVendorProductRequest(
    string? NameAr,
    string? NameEn,
    string? ShortDescriptionAr,
    string? ShortDescriptionEn,
    string? DescriptionAr,
    string? DescriptionEn,
    Guid? BrandId,
    Guid? CategoryId,
    bool? SubmitForReview,
    decimal? Price,
    decimal? CompareAtPrice,
    int? InitialQuantity,
    UpdateVendorVariantRequest[]? Variants);

public sealed record UpdateVendorVariantRequest(
    Guid? Id,
    decimal? Price,
    decimal? CompareAtPrice,
    int? MinOrderQuantity,
    int? InitialQuantity);

public sealed record PreviewImportRequest(Guid FileAssetId, string Format, ImportRowRequest[]? Rows);

public sealed record ImportRowRequest(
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

public sealed record ConfirmImportRequest(Guid JobId, bool? SubmitForReview);
