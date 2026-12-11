using System.Buffers.Text;
using System.Globalization;
using System.Text;
using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Shopping;

/// <summary>The wishlist cursor is opaque: creation time plus id, newest first.</summary>
public static class WishlistCursor
{
    public static string Encode(DateTimeOffset createdAt, Guid id) =>
        Base64Url.EncodeToString(Encoding.UTF8.GetBytes(
            $"{createdAt.UtcTicks.ToString(CultureInfo.InvariantCulture)}:{id:N}"));

    public static (DateTimeOffset CreatedAt, Guid Id) Decode(string cursor)
    {
        try
        {
            var text = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(cursor));
            var parts = text.Split(':');

            if (parts.Length != 2
                || !long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks)
                || !Guid.TryParseExact(parts[1], "N", out var id))
            {
                throw new BusinessRuleException(ErrorCodes.InvalidCursor);
            }

            return (new DateTimeOffset(ticks, TimeSpan.Zero), id);
        }
        catch (FormatException)
        {
            throw new BusinessRuleException(ErrorCodes.InvalidCursor);
        }
    }
}

/// <summary>`GET /wishlist` — the caller's own saved variants, newest first.</summary>
public sealed record ListWishlistQuery(string? Cursor, int Limit)
    : IRequirePermission, IRequest<CursorPage<WishlistItemDto>>
{
    public string Permission => Permissions.WishlistRead;
}

public sealed class ListWishlistValidator : AbstractValidator<ListWishlistQuery>
{
    public ListWishlistValidator() => RuleFor(x => x.Limit).InclusiveBetween(1, 100);
}

public sealed class ListWishlistHandler(
    IWishlistStore wishlist,
    ICallerContextAccessor callers) : IRequestHandler<ListWishlistQuery, CursorPage<WishlistItemDto>>
{
    public async Task<CursorPage<WishlistItemDto>> Handle(
        ListWishlistQuery request,
        CancellationToken cancellationToken)
    {
        var userId = (callers.Caller ?? throw new UnAuthorizedException()).UserId;
        var limit = Math.Clamp(request.Limit, 1, 100);

        DateTimeOffset? beforeAt = null;
        Guid? beforeId = null;

        if (!string.IsNullOrWhiteSpace(request.Cursor))
        {
            var (createdAt, id) = WishlistCursor.Decode(request.Cursor);
            beforeAt = createdAt;
            beforeId = id;
        }

        var rows = await wishlist.ListAsync(userId, beforeAt, beforeId, limit + 1, cancellationToken);
        var page = rows.Take(limit).ToArray();
        var next = rows.Count > limit
            ? WishlistCursor.Encode(page[^1].Item.CreatedAt, page[^1].Item.Id)
            : null;

        return new CursorPage<WishlistItemDto>(page.Select(ToDto).ToArray(), next, limit);
    }

    internal static WishlistItemDto ToDto(WishlistRow row) => new(
        row.Item.Id,
        row.Product.Id,
        row.Product.Slug,
        row.Product.NameAr,
        row.Product.NameEn,
        row.Variant.Id,
        row.Variant.Sku,
        row.Variant.NameAr,
        row.Variant.NameEn,
        row.Item.PriceWhenAdded is { } saved
            ? new Catalog.MoneyDto(saved, row.Item.Currency)
            : null,
        row.CurrentPrice is { } current
            ? new Catalog.MoneyDto(current, row.Item.Currency)
            : null,
        row.Item.PriceWhenAdded is { } was && row.CurrentPrice is { } now && now < was,
        Math.Max(0, row.Available),
        row.Available > 0,
        row.Item.CreatedAt);
}

/// <summary>`POST /wishlist/items` — one row per user and variant; a repeat returns the saved row.</summary>
public sealed record AddWishlistItemCommand(Guid ProductId, Guid? VariantId)
    : IRequirePermission, IRequest<AddWishlistItemResult>
{
    public string Permission => Permissions.WishlistWrite;
}

/// <summary>`Created` is false when the row already existed, so the route answers `200`.</summary>
public sealed record AddWishlistItemResult(WishlistItemDto Item, bool Created);

public sealed class AddWishlistItemValidator : AbstractValidator<AddWishlistItemCommand>
{
    public AddWishlistItemValidator() => RuleFor(x => x.ProductId).NotEmpty();
}

public sealed class AddWishlistItemHandler(
    IWishlistStore wishlist,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<AddWishlistItemCommand, AddWishlistItemResult>
{
    public async Task<AddWishlistItemResult> Handle(
        AddWishlistItemCommand request,
        CancellationToken cancellationToken)
    {
        var userId = (callers.Caller ?? throw new UnAuthorizedException()).UserId;

        if (await wishlist.FindPublishedProductAsync(request.ProductId, cancellationToken) is null)
        {
            throw new NotFoundException();
        }

        var variant = request.VariantId is { } variantId
            ? await wishlist.FindVariantAsync(variantId, cancellationToken)
            : await wishlist.FindDefaultVariantAsync(request.ProductId, cancellationToken);

        if (variant is null || variant.ProductId != request.ProductId)
        {
            throw new NotFoundException();
        }

        var existing = await wishlist.FindByVariantAsync(userId, variant.Id, cancellationToken);

        if (existing is not null)
        {
            var existingRow = await wishlist.FindRowAsync(userId, existing.Id, cancellationToken)
                ?? throw new NotFoundException();
            return new AddWishlistItemResult(ListWishlistHandler.ToDto(existingRow), false);
        }

        var price = await wishlist.CheapestActivePriceAsync(variant.Id, cancellationToken);
        var item = WishlistItem.Create(userId, variant.Id, price, "EGP", clock.GetUtcNow());
        await wishlist.AddAsync(item, cancellationToken);
        await wishlist.SaveChangesAsync(cancellationToken);

        var saved = await wishlist.FindRowAsync(userId, item.Id, cancellationToken)
            ?? throw new NotFoundException();

        return new AddWishlistItemResult(ListWishlistHandler.ToDto(saved), true);
    }
}

/// <summary>`DELETE /wishlist/items/{id}` — own rows only; a foreign id is `404`.</summary>
public sealed record RemoveWishlistItemCommand(Guid ItemId) : IRequirePermission, IRequest<Unit>
{
    public string Permission => Permissions.WishlistWrite;
}

public sealed class RemoveWishlistItemHandler(
    IWishlistStore wishlist,
    ICallerContextAccessor callers) : IRequestHandler<RemoveWishlistItemCommand, Unit>
{
    public async Task<Unit> Handle(RemoveWishlistItemCommand request, CancellationToken cancellationToken)
    {
        var userId = (callers.Caller ?? throw new UnAuthorizedException()).UserId;
        var item = await wishlist.FindAsync(userId, request.ItemId, cancellationToken)
            ?? throw new NotFoundException();

        wishlist.Remove(item);
        await wishlist.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
