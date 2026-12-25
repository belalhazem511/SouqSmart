using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Catalog.Governance;

/// <summary>`GET /admin/products`. The review queue is the product list with `awaitingReview`.</summary>
public sealed record ListAdminProductsQuery(
    string[] Statuses,
    string[] ReviewStatuses,
    Guid? CompanyId,
    Guid? CategoryId,
    string? Q,
    bool AwaitingReview,
    string Sort,
    int PageIndex,
    int PageSize) : IRequirePermission, IRequest<PaginatedResponse<AdminProductDto>>
{
    public string Permission => Permissions.AdminProductsReview;
}

public sealed class ListAdminProductsValidator : AbstractValidator<ListAdminProductsQuery>
{
    private static readonly string[] Sorts = ["submittedAt", "updatedAt", "status"];

    public ListAdminProductsValidator()
    {
        RuleFor(x => x.PageIndex).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Sort).Must(value => Sorts.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("sort must be submittedAt, updatedAt or status.");
        RuleForEach(x => x.Statuses).Must(value => Enum.TryParse<ProductStatus>(value, true, out _))
            .WithMessage("status is not a product status.");
        RuleForEach(x => x.ReviewStatuses).Must(value => Enum.TryParse<ProductReviewRequestStatus>(value, true, out _))
            .WithMessage("reviewStatus is not a review status.");
    }
}

public sealed class ListAdminProductsHandler(ICatalogGovernanceStore store)
    : IRequestHandler<ListAdminProductsQuery, PaginatedResponse<AdminProductDto>>
{
    public async Task<PaginatedResponse<AdminProductDto>> Handle(
        ListAdminProductsQuery request,
        CancellationToken cancellationToken)
    {
        var (items, total) = await store.ListAdminProductsAsync(
            new AdminProductFilter(
                request.Statuses,
                request.ReviewStatuses,
                request.CompanyId,
                request.CategoryId,
                request.Q,
                request.AwaitingReview,
                request.Sort.ToLowerInvariant() == "submittedat" ? "submittedAt"
                    : request.Sort.ToLowerInvariant() == "updatedat" ? "updatedAt"
                    : "status",
                request.PageIndex,
                request.PageSize),
            cancellationToken);

        return new PaginatedResponse<AdminProductDto>(
            request.PageIndex,
            request.PageSize,
            total,
            items.Select(row => row.ToAdminDto(Changes(row))).ToArray());
    }

    /// <summary>What the pending revision would change, so a reviewer never approves blind.</summary>
    internal static string[] Changes(GovernedProductRow row)
    {
        if (row.LatestReview is not { } review
            || review.Status != ProductReviewRequestStatus.Pending)
        {
            return [];
        }

        return ProductReviewSnapshot.Parse(review.Snapshot)?.ChangedFields(row.Product) ?? [];
    }
}

/// <summary>
/// `POST /admin/products/:id/approve`. The hash check is the substance: the reviewer approves a
/// snapshot, so a product that changed after the request is `409`, never a silent publish (INV-15).
/// </summary>
public sealed record ApproveProductCommand(
    Guid ProductId,
    Guid ReviewRequestId,
    string? Note,
    bool PublishImmediately) : IRequirePermission, IRequest<AdminProductDto>
{
    public string Permission => Permissions.AdminProductsReview;
}

public sealed class ApproveProductValidator : AbstractValidator<ApproveProductCommand>
{
    public ApproveProductValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.ReviewRequestId).NotEmpty();
    }
}

public sealed class ApproveProductHandler(
    ICatalogGovernanceStore store,
    ICatalogStore catalog,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<ApproveProductCommand, AdminProductDto>
{
    public async Task<AdminProductDto> Handle(ApproveProductCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;

        var row = await store.FindProductRowAsync(request.ProductId, cancellationToken)
            ?? throw new NotFoundException();

        var review = await store.FindReviewAsync(request.ReviewRequestId, cancellationToken)
            ?? throw new NotFoundException();

        if (review.ProductId != row.Product.Id)
        {
            throw new NotFoundException();
        }

        if (review.Status != ProductReviewRequestStatus.Pending)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var snapshot = ProductReviewSnapshot.Parse(review.Snapshot)
            ?? throw new BusinessRuleException(ErrorCodes.Conflict);

        var changes = snapshot.ChangedFields(row.Product);

        // Two independent checks: the stored snapshot was not altered, and the live product still
        // matches what the reviewer saw. Either mismatch is `409 CONFLICT` (contract §12).
        // A Published product's pending revision is a proposal: the live row keeps the old values
        // until this approval applies the snapshot, and the open-review lock already refuses a
        // second vendor edit while the revision is pending (persistence audit part 4).
        var liveMatchesSnapshot = row.Product.Status == ProductStatus.Published
            || ProductReviewSnapshot.Of(row.Product).Hash() == review.SnapshotHash;

        if (snapshot.Hash() != review.SnapshotHash || !liveMatchesSnapshot)
        {
            throw new BusinessRuleException(ErrorCodes.Conflict);
        }

        if (!snapshot.IsBilingualComplete)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        row.Product.ApplySharedFields(
            snapshot.NameAr!,
            snapshot.NameEn!,
            snapshot.ShortDescriptionAr,
            snapshot.ShortDescriptionEn,
            snapshot.DescriptionAr,
            snapshot.DescriptionEn,
            snapshot.BrandId,
            snapshot.CategoryId,
            now);

        // A revision of a live product is already Published; approving it must not try to publish
        // again (publishImmediately defaults to true at the route).
        if (request.PublishImmediately && row.Product.Status != ProductStatus.Published)
        {
            var variants = await catalog.ListVariantsAsync(row.Product.Id, includeInactive: false, cancellationToken);
            var media = await catalog.ListMediaAsync([row.Product.Id], cancellationToken);

            row.Product.Publish(
                hasActiveVariant: variants.Count > 0,
                hasPrimaryImage: media.Any(item => item.IsPrimary),
                now);
        }

        review.Approve(caller.UserId, request.Note, now);

        await NotifyCompanyAsync(store, companies, row.Product.SubmittedByCompanyId, now,
            "ProductApproved",
            "تمت الموافقة على منتجك",
            "Your product was approved",
            "تمت الموافقة على منتجك وأصبح متاحاً.",
            "Your product is approved.",
            cancellationToken);

        store.AddAudit(AuditLog.Record(
            "ProductReviewApproved",
            nameof(ProductReviewRequest),
            review.Id.ToString(),
            now,
            caller.UserId,
            data: $"{{\"productId\":\"{row.Product.Id}\"}}"));

        await store.SaveChangesAsync(cancellationToken);

        var updated = await store.FindProductRowAsync(row.Product.Id, cancellationToken)
            ?? throw new NotFoundException();

        return updated.ToAdminDto(changes);
    }

    internal static async Task NotifyCompanyAsync(
        ICatalogGovernanceStore store,
        ICompanyStore companies,
        Guid? companyId,
        DateTimeOffset now,
        string type,
        string titleAr,
        string titleEn,
        string bodyAr,
        string bodyEn,
        CancellationToken cancellationToken)
    {
        if (companyId is not { } id)
        {
            return;
        }

        var memberships = await companies.ListMembershipsOfCompanyAsync(id, cancellationToken);

        foreach (var membership in memberships.Where(membership => membership.IsOwner))
        {
            store.AddNotification(Notification.Create(
                membership.UserAccountId, type, titleAr, titleEn, bodyAr, bodyEn, now));
        }
    }
}

/// <summary>
/// `POST /admin/products/:id/reject`. Rejecting a revision of a live product leaves the live
/// values untouched; the reason is stored with both languages (contract §12).
/// </summary>
public sealed record RejectProductCommand(
    Guid ProductId,
    Guid ReviewRequestId,
    string ReasonCode,
    string ReasonAr,
    string ReasonEn,
    string[] FieldPaths) : IRequirePermission, IRequest<AdminProductDto>
{
    public string Permission => Permissions.AdminProductsReview;
}

public sealed class RejectProductValidator : AbstractValidator<RejectProductCommand>
{
    private static readonly string[] ReasonCodes =
        ["IncompleteContent", "WrongCategory", "Prohibited", "Misleading", "Duplicate", "PricingPolicy", "Other"];

    public RejectProductValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.ReviewRequestId).NotEmpty();
        RuleFor(x => x.ReasonCode).Must(value => ReasonCodes.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("reasonCode is not in the closed set.");
        RuleFor(x => x.ReasonAr).NotEmpty().MaximumLength(500);
        RuleFor(x => x.ReasonEn).NotEmpty().MaximumLength(500);
    }
}

public sealed class RejectProductHandler(
    ICatalogGovernanceStore store,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<RejectProductCommand, AdminProductDto>
{
    public async Task<AdminProductDto> Handle(RejectProductCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;

        var row = await store.FindProductRowAsync(request.ProductId, cancellationToken)
            ?? throw new NotFoundException();

        var review = await store.FindReviewAsync(request.ReviewRequestId, cancellationToken)
            ?? throw new NotFoundException();

        if (review.ProductId != row.Product.Id)
        {
            throw new NotFoundException();
        }

        if (review.Status != ProductReviewRequestStatus.Pending)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var changes = ReviewSnapshotChanges(row.Product, review);

        review.Reject(
            caller.UserId,
            GovernanceSupport.ReasonJson(request.ReasonCode, request.ReasonAr, request.ReasonEn, request.FieldPaths),
            now);

        await ApproveProductHandler.NotifyCompanyAsync(store, companies, row.Product.SubmittedByCompanyId, now,
            "ProductRejected",
            "تم رفض منتجك",
            "Your product was rejected",
            request.ReasonAr,
            request.ReasonEn,
            cancellationToken);

        store.AddAudit(AuditLog.Record(
            "ProductReviewRejected",
            nameof(ProductReviewRequest),
            review.Id.ToString(),
            now,
            caller.UserId,
            data: $"{{\"productId\":\"{row.Product.Id}\",\"reasonCode\":\"{request.ReasonCode}\"}}"));

        await store.SaveChangesAsync(cancellationToken);

        var updated = await store.FindProductRowAsync(row.Product.Id, cancellationToken)
            ?? throw new NotFoundException();

        return updated.ToAdminDto(changes);
    }

    private static string[] ReviewSnapshotChanges(Product product, ProductReviewRequest review) =>
        ProductReviewSnapshot.Parse(review.Snapshot)?.ChangedFields(product) ?? [];
}
