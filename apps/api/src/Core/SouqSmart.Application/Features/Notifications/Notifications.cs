using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Features.Accounts;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Notifications;

public sealed record NotificationListDto(
    IReadOnlyList<NotificationDto> Items,
    int UnreadCount,
    int PageIndex,
    int PageSize,
    int TotalCount);

/// <summary>`GET /notifications`. Own rows only; newest first.</summary>
public sealed record ListNotificationsQuery(int PageIndex, int PageSize)
    : IRequirePermission, IRequest<NotificationListDto>
{
    public string Permission => Permissions.NotificationRead;
}

public sealed class ListNotificationsValidator : AbstractValidator<ListNotificationsQuery>
{
    public ListNotificationsValidator()
    {
        RuleFor(x => x.PageIndex).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
    }
}

public sealed class ListNotificationsHandler(
    IAccountStore accountStore,
    ICallerContextAccessor callerAccessor) : IRequestHandler<ListNotificationsQuery, NotificationListDto>
{
    public async Task<NotificationListDto> Handle(ListNotificationsQuery request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;

        var (items, total) = await accountStore.ListNotificationsAsync(
            caller.UserId, request.PageIndex, request.PageSize, cancellationToken);

        var unread = await accountStore.CountUnreadNotificationsAsync(caller.UserId, cancellationToken);

        return new NotificationListDto(
            items.Select(ToDto).ToArray(),
            unread,
            request.PageIndex,
            request.PageSize,
            total);
    }

    internal static NotificationDto ToDto(Notification notification) =>
        new(
            notification.Id,
            notification.Type,
            notification.TitleAr,
            notification.TitleEn,
            notification.BodyAr,
            notification.BodyEn,
            notification.Link,
            notification.IsRead,
            notification.CreatedAt,
            notification.ReadAt);
}

/// <summary>`PATCH /notifications/:id/read`. Idempotent.</summary>
public sealed record MarkNotificationReadCommand(Guid Id)
    : IRequirePermission, IRequest<NotificationDto>
{
    public string Permission => Permissions.NotificationRead;
}

public sealed class MarkNotificationReadHandler(
    IAccountStore accountStore,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<MarkNotificationReadCommand, NotificationDto>
{
    public async Task<NotificationDto> Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;

        var notification = await accountStore.FindNotificationAsync(caller.UserId, request.Id, cancellationToken)
            ?? throw new NotFoundException();

        notification.MarkRead(clock.UtcNow);
        await accountStore.SaveChangesAsync(cancellationToken);

        return ListNotificationsHandler.ToDto(notification);
    }
}
