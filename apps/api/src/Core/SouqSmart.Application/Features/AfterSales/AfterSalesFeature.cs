using System.Text.Json;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.AfterSales;

public sealed record ReturnItemDto(Guid OrderItemId, string ProductNameAr, string ProductNameEn, int Quantity, string Reason, string? Note, decimal RefundAmount);
public sealed record ReturnSummaryDto(Guid Id, string Reference, string Status, Guid OrderId, int ItemCount, DateTimeOffset RequestedAt, DateTimeOffset UpdatedAt, decimal RefundAmount, bool CanCancel);
public sealed record ReturnDetailDto(ReturnSummaryDto Summary, IReadOnlyList<ReturnItemDto> Items, IReadOnlyList<StatusEventDto> Timeline, object? Refund, IReadOnlyList<DocumentRefDto> Evidence, IReadOnlyList<string> AllowedActions);
public sealed record WarrantyDto(Guid Id, Guid OrderId, Guid OrderItemId, string ProductNameAr, string ProductNameEn, string? SerialNumber, DateOnly StartsAt, DateOnly EndsAt, int DurationMonths, string? Provider, string Status, string? CoverageSummaryAr, string? CoverageSummaryEn);
public sealed record ReviewDto(Guid Id, Guid ProductId, Guid? OrderItemId, int Rating, string? Title, string? Body, IReadOnlyList<Guid> MediaFileIds, string Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, DateTimeOffset? PublishedAt);

internal static class AfterSalesSupport
{
    public static IReadOnlyList<Guid> ParseGuids(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return (JsonSerializer.Deserialize<List<Guid>>(json) ?? []).ToArray(); }
        catch (JsonException) { return []; }
    }

    public static string SerializeGuids(IEnumerable<Guid>? ids) => JsonSerializer.Serialize((ids ?? []).Distinct().ToArray());

    public static string SafeHtml(string? value) =>
        string.IsNullOrEmpty(value) ? string.Empty : value.Replace("<", "&lt;").Replace(">", "&gt;");

    public static ReviewDto ToDto(Review r) => new(r.Id, r.ProductId, r.OrderItemId, r.Rating, r.Title, r.Body, ParseGuids(r.MediaFileIds), r.Status.ToString(), r.CreatedAt, r.UpdatedAt ?? r.CreatedAt, r.PublishedAt);

    public static async Task ValidateOwnedFilesAsync(IFileAssetStore files, IEnumerable<Guid>? ids, Guid userId, int max, CancellationToken ct)
    {
        var list = (ids ?? []).Distinct().ToArray();
        if (list.Length > max) throw new BusinessRuleException(ErrorCodes.ValidationError);
        foreach (var id in list)
        {
            if (await files.FindOwnedAsync(id, userId, ct) is null) throw new NotFoundException();
        }
    }
}

// ---------------------------------------------------------------------------------------------
// Returns
// ---------------------------------------------------------------------------------------------

public sealed record CreateReturnItemInput(Guid OrderItemId, int Quantity, string? Reason, string? Note, string? Condition);
public sealed record CreateReturnCommand(Guid OrderId, IReadOnlyList<CreateReturnItemInput> Items, IReadOnlyList<Guid>? EvidenceFileAssetIds, string? PreferredResolution, Guid? PickupAddressId)
    : IRequireAuthenticatedCaller, IRequest<ReturnDetailDto>;

public sealed class CreateReturnHandler(IAfterSalesStore store, IFileAssetStore files, IAfterSalesSettings settings, ICallerContextAccessor callers)
    : IRequestHandler<CreateReturnCommand, ReturnDetailDto>
{
    public async Task<ReturnDetailDto> Handle(CreateReturnCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ReturnWrite)) throw new ForbiddenException();
        if (request.OrderId == Guid.Empty || request.Items is null || request.Items.Count is < 1 or > 100)
            throw new BusinessRuleException(ErrorCodes.ValidationError);

        if (!string.IsNullOrWhiteSpace(request.PreferredResolution)
            && (!Enum.TryParse<ReturnResolution>(request.PreferredResolution, true, out var res) || !Enum.IsDefined(res)))
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        else if (Enum.TryParse<ReturnResolution>(request.PreferredResolution, true, out var parsedRes) && parsedRes != ReturnResolution.Refund)
            throw new BusinessRuleException(ErrorCodes.PolicyTbd);

        if (request.PickupAddressId is { } addressId && await store.FindOwnedAddressAsync(caller.UserId, addressId, cancellationToken) is null)
            throw new NotFoundException();
        if (request.EvidenceFileAssetIds is { Count: > 10 }) throw new BusinessRuleException(ErrorCodes.ValidationError);
        await AfterSalesSupport.ValidateOwnedFilesAsync(files, request.EvidenceFileAssetIds, caller.UserId, 10, cancellationToken);

        var order = await store.FindOrderAsync(request.OrderId, cancellationToken);
        if (order is null || order.CustomerUserId != caller.UserId) throw new NotFoundException();
        if (order.Status is not (OrderStatus.Delivered or OrderStatus.Completed))
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);

        var requestedIds = request.Items.Select(i => i.OrderItemId).ToArray();
        if (requestedIds.Distinct().Count() != requestedIds.Length || requestedIds.Contains(Guid.Empty))
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        var items = (await store.ListOrderItemsAsync(requestedIds, cancellationToken)).ToDictionary(i => i.Id);
        if (items.Count != requestedIds.Length) throw new NotFoundException();
        if (items.Values.Any(i => i.OrderId != order.Id)) throw new NotFoundException();

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var now = await store.GetTransactionNowAsync(cancellationToken);
        var vendorOrders = await store.ListVendorOrdersAsync(order.Id, cancellationToken);
        var deliveredAt = vendorOrders.Where(v => v.DeliveredAt is not null).Select(v => v.DeliveredAt!.Value).DefaultIfEmpty(order.CompletedAt ?? order.PlacedAt).Max();
        if (settings.ReturnWindowDays <= 0) throw new BusinessRuleException(ErrorCodes.PolicyTbd);
        if (now > deliveredAt.AddDays(settings.ReturnWindowDays))
            throw new BusinessRuleException(ErrorCodes.ReturnWindowClosed);

        // Lock every referenced order item in a deterministic order so concurrent returns serialize (RACE-15, INV-60).
        var locked = new List<OrderItem>();
        foreach (var id in requestedIds.OrderBy(id => id))
        {
            locked.Add(await store.LockOrderItemAsync(id, cancellationToken) ?? throw new NotFoundException());
        }

        var lines = new List<(CreateReturnItemInput Input, OrderItem Item, decimal Refund)>();
        foreach (var input in request.Items)
        {
            if (input.Quantity <= 0) throw new BusinessRuleException(ErrorCodes.ValidationError);
            var item = locked.Single(i => i.Id == input.OrderItemId);
            if (item.Status is OrderItemStatus.Refunded or OrderItemStatus.Cancelled)
                throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
            var alreadyReturned = await store.SumReturnedQuantityAsync(item.Id, cancellationToken);
            if (alreadyReturned + input.Quantity > item.Quantity)
                throw new BusinessRuleException(ErrorCodes.ReturnQuantityExceeded);
            if (input.Reason is { Length: > 500 } || input.Note is { Length: > 1000 })
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            var share = Math.Round(item.LineTotal / item.Quantity * input.Quantity, 2, MidpointRounding.AwayFromZero);
            if (share > item.LineTotal) share = item.LineTotal;
            lines.Add((input, item, share));
        }

        var sequence = await store.NextSequenceAsync("return_numbers", cancellationToken);
        var firstReason = request.Items.Select(i => i.Reason).FirstOrDefault(r => Enum.TryParse<ReturnReason>(r, true, out var v) && Enum.IsDefined(v));
        if (!Enum.TryParse<ReturnReason>(firstReason ?? "Other", true, out var reason) || !Enum.IsDefined(reason))
            throw new BusinessRuleException(ErrorCodes.ValidationError);

        var returnNumber = $"RET-{now.UtcDateTime.Year}-{sequence:D6}";
        var entity = ReturnRequest.Create(
            returnNumber, order.Id, lines[0].Item.VendorOrderId, caller.UserId, reason,
            request.Items.Select(i => i.Note).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
            AfterSalesSupport.SerializeGuids(request.EvidenceFileAssetIds), ReturnResolution.Refund,
            request.PickupAddressId, now);
        await store.AddReturnAsync(entity, cancellationToken);

        var refundTotal = lines.Sum(l => l.Refund);
        var returnItems = new List<ReturnItem>();
        foreach (var line in lines)
        {
            if (line.Input.Condition is not null && (!Enum.TryParse<ReturnItemCondition>(line.Input.Condition, true, out var condition) || !Enum.IsDefined(condition)))
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            var ri = ReturnItem.Create(entity.Id, line.Item.Id, line.Input.Quantity, line.Input.Note ?? line.Input.Reason, line.Refund, now);
            await store.AddReturnItemAsync(ri, cancellationToken);
            returnItems.Add(ri);
        }

        await store.AddAuditAsync(AuditLog.Record("ReturnRequested", nameof(ReturnRequest), entity.Id.ToString(), now, caller.UserId,
            data: JsonSerializer.Serialize(new { status = entity.Status.ToString(), amount = refundTotal })), cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
        var detail = await ReturnQueries.BuildDetailAsync(store, files, entity, caller, false, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return detail;
    }
}

public sealed record GetReturnQuery(Guid Id) : IRequireAuthenticatedCaller, IRequest<ReturnDetailDto>;

public sealed class GetReturnHandler(IAfterSalesStore store, IFileAssetStore files, ICallerContextAccessor callers)
    : IRequestHandler<GetReturnQuery, ReturnDetailDto>
{
    public async Task<ReturnDetailDto> Handle(GetReturnQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ReturnRead) && !caller.Has(Permissions.VendorReturnRead) && !caller.Has(Permissions.AdminReturnsRead))
            throw new ForbiddenException();
        var entity = await store.FindReturnAsync(request.Id, cancellationToken);
        if (entity is null) throw new NotFoundException();

        var isOwner = entity.CustomerUserId == caller.UserId;
        var isAdmin = caller.Has(Permissions.AdminReturnsRead);
        var isVendor = false;
        if (!isOwner && !isAdmin)
        {
            if (!caller.Has(Permissions.VendorReturnRead)) throw new NotFoundException();
            var vendorOrders = await store.ListVendorOrdersAsync(entity.OrderId, cancellationToken);
            foreach (var vo in vendorOrders)
            {
                if (await store.UserBelongsToCompanyAsync(caller.UserId, vo.CompanyId, cancellationToken)) { isVendor = true; break; }
            }
        }
        if (!isOwner && !isAdmin && !isVendor) throw new NotFoundException();
        return await ReturnQueries.BuildDetailAsync(store, files, entity, caller, isAdmin, DateTimeOffset.UtcNow, cancellationToken);
    }
}

internal static class ReturnQueries
{
    public static async Task<ReturnDetailDto> BuildDetailAsync(IAfterSalesStore store, IFileAssetStore files, ReturnRequest entity, CallerContext caller, bool isAdmin, DateTimeOffset now, CancellationToken ct)
    {
        var items = await store.ListReturnItemsAsync(entity.Id, ct);
        var orderItems = (await store.ListOrderItemsAsync(items.Select(i => i.OrderItemId).ToArray(), ct)).ToDictionary(i => i.Id);
        var itemDtos = items.Select(i =>
        {
            orderItems.TryGetValue(i.OrderItemId, out var oi);
            return new ReturnItemDto(i.OrderItemId, oi?.ProductNameAr ?? "", oi?.ProductNameEn ?? "", i.Quantity,
                i.Reason ?? entity.Reason.ToString(), i.Reason, i.RefundAmount);
        }).ToArray();
        var audits = await store.ListAuditAsync(nameof(ReturnRequest), entity.Id, 50, ct);
        var timeline = audits.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
            .Select(a => new StatusEventDto(a.CreatedAt, entity.Status.ToString(), a.ActorRole, a.Action)).ToArray();
        var evidence = new List<DocumentRefDto>();
        foreach (var id in AfterSalesSupport.ParseGuids(entity.EvidenceFileIds))
        {
            var asset = await files.FindAsync(id, ct);
            if (asset is not null)
                evidence.Add(new DocumentRefDto(asset.Id, asset.Purpose, asset.FileName, asset.MimeType, asset.ScanStatus.ToString(), asset.CreatedAt));
        }
        var summary = new ReturnSummaryDto(entity.Id, entity.ReturnNumber, entity.Status.ToString(), entity.OrderId, items.Count, entity.RequestedAt, entity.UpdatedAt ?? entity.CreatedAt, entity.RefundAmount, entity.CanCancel);
        var allowed = new List<string>();
        if (entity.CanCancel && (entity.CustomerUserId == caller.UserId || isAdmin)) allowed.Add("cancel");
        object? refund = entity.RefundAmount > 0 ? new { amount = entity.RefundAmount, currency = "EGP", status = entity.Status == ReturnRequestStatus.Refunded ? "Completed" : "Pending" } : null;
        return new ReturnDetailDto(summary, itemDtos, timeline, refund, evidence, allowed);
    }
}

// ---------------------------------------------------------------------------------------------
// Warranties
// ---------------------------------------------------------------------------------------------

public sealed record ListWarrantiesQuery(IReadOnlyList<string>? Status, Guid? ProductId, string? Sort, int PageIndex, int PageSize)
    : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<WarrantyDto>>;

public sealed class ListWarrantiesHandler(IAfterSalesStore store, ICallerContextAccessor callers)
    : IRequestHandler<ListWarrantiesQuery, PaginatedResponse<WarrantyDto>>
{
    public async Task<PaginatedResponse<WarrantyDto>> Handle(ListWarrantiesQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.WarrantyRead)) throw new ForbiddenException();
        if (request.PageIndex < 1 || request.PageSize is < 1 or > 100) throw new BusinessRuleException(ErrorCodes.ValidationError);
        var sort = string.IsNullOrWhiteSpace(request.Sort) ? "-endsAt" : request.Sort;
        var (rows, total) = await store.ListWarrantiesAsync(caller.UserId, request.Status ?? [], request.ProductId, sort, request.PageIndex, request.PageSize, cancellationToken);
        var orderItems = (await store.ListOrderItemsAsync(rows.Select(r => r.OrderItemId).Distinct().ToArray(), cancellationToken)).ToDictionary(i => i.Id);
        var data = rows.Select(w =>
        {
            orderItems.TryGetValue(w.OrderItemId, out var oi);
            return new WarrantyDto(w.Id, oi?.OrderId ?? Guid.Empty, w.OrderItemId, oi?.ProductNameAr ?? "", oi?.ProductNameEn ?? "", null,
                w.StartDate, w.EndDate, w.DurationMonths, w.Provider?.ToString(), w.Status.ToString(), w.TermsAr, w.TermsEn);
        }).ToArray();
        return new PaginatedResponse<WarrantyDto>(request.PageIndex, request.PageSize, total, data);
    }
}

// ---------------------------------------------------------------------------------------------
// Reviews
// ---------------------------------------------------------------------------------------------

public sealed record CreateReviewCommand(Guid OrderItemId, int Rating, string? Title, string? Body, IReadOnlyList<Guid>? MediaFileAssetIds, bool ReviewCompany)
    : IRequireAuthenticatedCaller, IRequest<ReviewDto>;

public sealed class CreateReviewHandler(IAfterSalesStore store, IFileAssetStore files, ICallerContextAccessor callers)
    : IRequestHandler<CreateReviewCommand, ReviewDto>
{
    public async Task<ReviewDto> Handle(CreateReviewCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ReviewWrite)) throw new ForbiddenException();
        if (request.OrderItemId == Guid.Empty || request.Rating is < 1 or > 5) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (request.Title is { Length: > 200 } || request.Body is { Length: > 4000 }) throw new BusinessRuleException(ErrorCodes.ValidationError);
        await AfterSalesSupport.ValidateOwnedFilesAsync(files, request.MediaFileAssetIds, caller.UserId, 5, cancellationToken);

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var now = await store.GetTransactionNowAsync(cancellationToken);
        var item = await store.LockOrderItemAsync(request.OrderItemId, cancellationToken);
        if (item is null) throw new NotFoundException();
        var order = await store.FindOrderAsync(item.OrderId, cancellationToken);
        if (order is null || order.CustomerUserId != caller.UserId) throw new NotFoundException();
        if (order.Status is not (OrderStatus.Delivered or OrderStatus.Completed) || item.ProductId is null)
            throw new BusinessRuleException(ErrorCodes.ReviewNotEligible);
        var returned = await store.SumReturnedQuantityAsync(item.Id, cancellationToken);
        if (returned >= item.Quantity || item.Status == OrderItemStatus.Refunded)
            throw new BusinessRuleException(ErrorCodes.ReviewNotEligible);
        if (await store.FindReviewByOrderItemAsync(item.Id, cancellationToken) is not null)
            throw new BusinessRuleException(ErrorCodes.ReviewAlreadySubmitted);

        Guid? companyId = null;
        if (request.ReviewCompany)
        {
            var vendorOrder = (await store.ListVendorOrdersAsync(order.Id, cancellationToken)).FirstOrDefault(v => v.Id == item.VendorOrderId);
            companyId = vendorOrder?.CompanyId;
        }

        var review = Review.Create(item.ProductId.Value, item.ProductVariantId, item.Id, companyId, caller.UserId,
            request.Rating, request.Title, request.Body, AfterSalesSupport.SerializeGuids(request.MediaFileAssetIds), now);
        await store.AddReviewAsync(review, cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
        await store.RecomputeProductRatingAsync(item.ProductId.Value, cancellationToken);
        if (companyId is { } cid) await store.RecomputeCompanyRatingAsync(cid, cancellationToken);
        await store.AddAuditAsync(AuditLog.Record("ReviewPublished", nameof(Review), review.Id.ToString(), now, caller.UserId), cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return AfterSalesSupport.ToDto(review);
    }
}

public sealed record UpdateReviewCommand(Guid Id, int? Rating, string? Title, string? Body, IReadOnlyList<Guid>? MediaFileAssetIds)
    : IRequireAuthenticatedCaller, IRequest<ReviewDto>;

public sealed class UpdateReviewHandler(IAfterSalesStore store, IFileAssetStore files, IAfterSalesSettings settings, ICallerContextAccessor callers)
    : IRequestHandler<UpdateReviewCommand, ReviewDto>
{
    public async Task<ReviewDto> Handle(UpdateReviewCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ReviewWrite)) throw new ForbiddenException();
        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var now = await store.GetTransactionNowAsync(cancellationToken);
        var review = await store.FindReviewAsync(request.Id, cancellationToken);
        if (review is null || review.CustomerUserId != caller.UserId) throw new NotFoundException();
        if (settings.ReviewEditWindowDays <= 0 || now > review.CreatedAt.AddDays(settings.ReviewEditWindowDays))
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        await AfterSalesSupport.ValidateOwnedFilesAsync(files, request.MediaFileAssetIds, caller.UserId, 5, cancellationToken);
        review.Edit(request.Rating ?? review.Rating, request.Title ?? review.Title, request.Body ?? review.Body,
            request.MediaFileAssetIds is null ? review.MediaFileIds : AfterSalesSupport.SerializeGuids(request.MediaFileAssetIds), now);
        await store.SaveChangesAsync(cancellationToken);
        await store.RecomputeProductRatingAsync(review.ProductId, cancellationToken);
        if (review.CompanyId is { } cid) await store.RecomputeCompanyRatingAsync(cid, cancellationToken);
        await store.AddAuditAsync(AuditLog.Record("ReviewEdited", nameof(Review), review.Id.ToString(), now, caller.UserId), cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return AfterSalesSupport.ToDto(review);
    }
}

public sealed record ListProductReviewsQuery(Guid ProductId, int PageIndex, int PageSize) : IRequest<PaginatedResponse<ReviewDto>>;
public sealed class ListProductReviewsHandler(IAfterSalesStore store) : IRequestHandler<ListProductReviewsQuery, PaginatedResponse<ReviewDto>>
{
    public async Task<PaginatedResponse<ReviewDto>> Handle(ListProductReviewsQuery request, CancellationToken cancellationToken)
    {
        if (request.PageIndex < 1 || request.PageSize is < 1 or > 100) throw new BusinessRuleException(ErrorCodes.ValidationError);
        var product = await store.FindProductAsync(request.ProductId, cancellationToken);
        if (product is null || !product.IsPubliclyVisible) throw new NotFoundException();
        var (rows, total) = await store.ListProductReviewsAsync(request.ProductId, request.PageIndex, request.PageSize, cancellationToken);
        return new PaginatedResponse<ReviewDto>(request.PageIndex, request.PageSize, total, rows.Select(AfterSalesSupport.ToDto).ToArray());
    }
}

public sealed record ListCompanyReviewsQuery(Guid CompanyId, int PageIndex, int PageSize) : IRequest<PaginatedResponse<ReviewDto>>;
public sealed class ListCompanyReviewsHandler(IAfterSalesStore store) : IRequestHandler<ListCompanyReviewsQuery, PaginatedResponse<ReviewDto>>
{
    public async Task<PaginatedResponse<ReviewDto>> Handle(ListCompanyReviewsQuery request, CancellationToken cancellationToken)
    {
        if (request.PageIndex < 1 || request.PageSize is < 1 or > 100) throw new BusinessRuleException(ErrorCodes.ValidationError);
        var company = await store.FindCompanyAsync(request.CompanyId, cancellationToken);
        if (company is null) throw new NotFoundException();
        var (rows, total) = await store.ListCompanyReviewsAsync(request.CompanyId, request.PageIndex, request.PageSize, cancellationToken);
        return new PaginatedResponse<ReviewDto>(request.PageIndex, request.PageSize, total, rows.Select(AfterSalesSupport.ToDto).ToArray());
    }
}
