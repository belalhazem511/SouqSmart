using System.Text.Json;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.AfterSales;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Support;

public sealed record TicketParticipantDto(string DisplayName, string Role);
public sealed record MessageDto(Guid Id, Guid ConversationId, string Body, IReadOnlyList<DocumentRefDto> Attachments, bool IsFromMe, bool IsInternal, DateTimeOffset SentAt, DateTimeOffset? ReadAt);
public sealed record TicketDto(Guid Id, string Reference, string Subject, string Category, string Status, string Priority, DateTimeOffset CreatedAt, DateTimeOffset? LastMessageAt, int UnreadCount, object? AssignedTo, Guid ConversationId);
public sealed record TicketDetailDto(TicketDto Ticket, CursorPage<MessageDto> Messages, IReadOnlyList<string> AllowedActions);
public sealed record ConversationDto(Guid Id, string Type, string? Subject, IReadOnlyList<TicketParticipantDto> Participants, string? LastMessagePreview, DateTimeOffset? LastMessageAt, int UnreadCount, Guid? TicketId);
public sealed record ConversationStartResult(ConversationDto Conversation, bool Created);
public sealed record SendMessageResult(MessageDto Message, bool Created);

internal static class SupportRules
{
    public static bool IsStaffSide(CallerContext caller) =>
        caller.IsInRole(RoleCodes.Staff) || caller.IsInRole(RoleCodes.Admin) || caller.IsInRole(RoleCodes.SuperAdmin);

    public static async Task<bool> CanAccessAsync(IAfterSalesStore store, Conversation c, CallerContext caller, CancellationToken ct)
    {
        if (IsStaffSide(caller)) return true;
        if (c.CustomerUserId == caller.UserId || c.CounterpartyUserId == caller.UserId) return true;
        if (c.CounterpartyCompanyId is { } companyId)
            return await store.UserBelongsToCompanyAsync(caller.UserId, companyId, ct);
        return false;
    }

    public static async Task<MessageDto> ToDtoAsync(Message m, Guid viewerUserId, IFileAssetStore files, CancellationToken ct)
    {
        var attachments = new List<DocumentRefDto>();
        foreach (var id in AfterSalesSupport.ParseGuids(m.AttachmentFileIds))
        {
            var asset = await files.FindAsync(id, ct);
            if (asset is not null)
                attachments.Add(new DocumentRefDto(asset.Id, asset.Purpose, asset.FileName, asset.MimeType, asset.ScanStatus.ToString(), asset.CreatedAt));
        }
        return new MessageDto(m.Id, m.ConversationId, AfterSalesSupport.SafeHtml(m.Body), attachments, m.SenderUserId == viewerUserId, m.IsInternal, m.CreatedAt, m.ReadAt);
    }

    public static async Task<TicketDto> ToTicketDtoAsync(IAfterSalesStore store, SupportTicket ticket, Conversation? conversation, Guid viewerUserId, bool staffSide, CancellationToken ct)
    {
        var unread = conversation is null ? 0 : (staffSide && ticket.CustomerUserId != viewerUserId ? conversation.StaffUnreadCount : conversation.CustomerUnreadCount);
        object? assigned = null;
        if (ticket.AssignedToUserId is { } assignedId)
        {
            var users = await store.ListUsersAsync([assignedId], ct);
            var user = users.FirstOrDefault();
            if (user is not null) assigned = new { displayName = $"{user.FirstName} {user.LastName}".Trim() };
        }
        return new TicketDto(ticket.Id, ticket.TicketNumber, ticket.Subject, ticket.Category.ToString(), ticket.Status.ToString(),
            ticket.Priority.ToString(), ticket.CreatedAt, ticket.LastMessageAt, unread, assigned, conversation?.Id ?? Guid.Empty);
    }

    public static async Task<ConversationDto> ToConversationDtoAsync(IAfterSalesStore store, Conversation c, Guid viewerUserId, bool staffSide, CancellationToken ct)
    {
        var ids = new List<Guid> { c.CustomerUserId };
        if (c.CounterpartyUserId is { } uid) ids.Add(uid);
        var users = (await store.ListUsersAsync(ids.Distinct().ToArray(), ct)).ToDictionary(u => u.Id);
        var participants = new List<TicketParticipantDto>();
        if (users.TryGetValue(c.CustomerUserId, out var customer))
            participants.Add(new TicketParticipantDto($"{customer.FirstName} {customer.LastName}".Trim(), "Customer"));
        if (c.CounterpartyUserId is { } cp && users.TryGetValue(cp, out var cpUser))
            participants.Add(new TicketParticipantDto($"{cpUser.FirstName} {cpUser.LastName}".Trim(), c.Type == ConversationType.Support ? "Support" : "Vendor"));
        if (c.Type == ConversationType.Support && participants.All(p => p.Role != "Support"))
            participants.Add(new TicketParticipantDto("Support", "Support"));
        var unread = c.CustomerUserId == viewerUserId ? c.CustomerUnreadCount : (staffSide ? c.StaffUnreadCount : c.CounterpartyUnreadCount);
        return new ConversationDto(c.Id, c.Type.ToString(), c.Subject, participants, c.LastMessagePreview, c.LastMessageAt, unread, c.SupportTicketId);
    }
}

// ---------------------------------------------------------------------------------------------
// Support tickets
// ---------------------------------------------------------------------------------------------

public sealed record CreateTicketCommand(string? Subject, string? Category, string? Description, Guid? OrderId, IReadOnlyList<Guid>? Attachments, string? Priority)
    : IRequireAuthenticatedCaller, IRequest<TicketDetailDto>;

public sealed class CreateTicketHandler(IAfterSalesStore store, IFileAssetStore files, IAfterSalesSettings settings, ICallerContextAccessor callers)
    : IRequestHandler<CreateTicketCommand, TicketDetailDto>
{
    public async Task<TicketDetailDto> Handle(CreateTicketCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.SupportWrite)) throw new ForbiddenException();
        if (SupportRules.IsStaffSide(caller)) throw new ForbiddenException();
        if (string.IsNullOrWhiteSpace(request.Subject) || request.Subject.Trim().Length > 200) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length is < 1 or > 5000) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (!Enum.TryParse<TicketCategory>(request.Category ?? "Other", true, out var category) || !Enum.IsDefined(category)) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (!Enum.TryParse<TicketPriority>(request.Priority ?? "Normal", true, out var priority) || !Enum.IsDefined(priority)) throw new BusinessRuleException(ErrorCodes.ValidationError);
        await AfterSalesSupport.ValidateOwnedFilesAsync(files, request.Attachments, caller.UserId, 5, cancellationToken);
        if (request.OrderId is { } orderId)
        {
            var order = await store.FindOrderAsync(orderId, cancellationToken);
            if (order is null || order.CustomerUserId != caller.UserId) throw new NotFoundException();
        }

        var subject = request.Subject.Trim();
        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        await store.AcquireDuplicateTicketLockAsync(caller.UserId, subject, cancellationToken);
        var now = await store.GetTransactionNowAsync(cancellationToken);
        var duplicate = await store.FindDuplicateOpenTicketAsync(caller.UserId, subject, now.AddSeconds(-settings.DuplicateTicketWindowSeconds), cancellationToken);
        if (duplicate is not null)
            throw new BusinessRuleException(ErrorCodes.Conflict) { Detail = duplicate.Id.ToString() };

        var sequence = await store.NextSequenceAsync("support_ticket_numbers", cancellationToken);
        var ticket = SupportTicket.Create($"TKT-{now.UtcDateTime.Year}-{sequence:D6}", caller.UserId, null, request.OrderId, subject, category, priority, now);
        await store.AddTicketAsync(ticket, cancellationToken);
        var conversation = Conversation.Create(ConversationType.Support, ticket.Id, null, null, caller.UserId, null, null, subject, now);
        await store.AddConversationAsync(conversation, cancellationToken);
        var message = Message.Create(conversation.Id, caller.UserId, request.Description, AfterSalesSupport.SerializeGuids(request.Attachments), false, null, null, now);
        await store.AddMessageAsync(message, cancellationToken);
        conversation.AcceptMessage(caller.UserId, true, false, false, message.Body, now);
        await store.AddAuditAsync(AuditLog.Record("SupportTicketCreated", nameof(SupportTicket), ticket.Id.ToString(), now, caller.UserId), cancellationToken);
        foreach (var adminId in await store.ListAdminUserIdsAsync(cancellationToken))
        {
            await store.AddNotificationAsync(Notification.Create(adminId, "SupportTicketCreated", "تذكرة دعم جديدة", "New support ticket",
                $"تذكرة دعم جديدة {ticket.TicketNumber}: {ticket.Subject}", $"New support ticket {ticket.TicketNumber}: {ticket.Subject}", now, "/admin/support/tickets/" + ticket.Id), cancellationToken);
        }
        await store.SaveChangesAsync(cancellationToken);
        var dto = await SupportRules.ToTicketDtoAsync(store, ticket, conversation, caller.UserId, false, cancellationToken);
        var messageDto = await SupportRules.ToDtoAsync(message, caller.UserId, files, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new TicketDetailDto(dto, new CursorPage<MessageDto>([messageDto], null, 1), ["reply"]);
    }
}

public sealed record ListTicketsQuery(IReadOnlyList<string>? Status, IReadOnlyList<string>? Category, DateTimeOffset? CreatedFrom, DateTimeOffset? CreatedTo, string? Sort, int PageIndex, int PageSize)
    : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<TicketDto>>;

public sealed class ListTicketsHandler(IAfterSalesStore store, ICallerContextAccessor callers) : IRequestHandler<ListTicketsQuery, PaginatedResponse<TicketDto>>
{
    public async Task<PaginatedResponse<TicketDto>> Handle(ListTicketsQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.SupportRead)) throw new ForbiddenException();
        if (request.PageIndex < 1 || request.PageSize is < 1 or > 100) throw new BusinessRuleException(ErrorCodes.ValidationError);
        var staffSide = SupportRules.IsStaffSide(caller);
        var sort = string.IsNullOrWhiteSpace(request.Sort) ? "-lastMessageAt" : request.Sort;
        var (rows, total) = await store.ListTicketsAsync(staffSide ? null : caller.UserId, request.Status ?? [], request.Category ?? [],
            request.CreatedFrom, request.CreatedTo, sort, request.PageIndex, request.PageSize, cancellationToken);
        var data = new List<TicketDto>(rows.Count);
        foreach (var ticket in rows)
        {
            var conversation = await store.FindConversationForTicketAsync(ticket.Id, cancellationToken);
            data.Add(await SupportRules.ToTicketDtoAsync(store, ticket, conversation, caller.UserId, staffSide && ticket.CustomerUserId != caller.UserId, cancellationToken));
        }
        return new PaginatedResponse<TicketDto>(request.PageIndex, request.PageSize, total, data);
    }
}

public sealed record GetTicketQuery(Guid Id, Guid? MessageCursor, int? MessageLimit) : IRequireAuthenticatedCaller, IRequest<TicketDetailDto>;

public sealed class GetTicketHandler(IAfterSalesStore store, IFileAssetStore files, ICallerContextAccessor callers)
    : IRequestHandler<GetTicketQuery, TicketDetailDto>
{
    public async Task<TicketDetailDto> Handle(GetTicketQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.SupportRead)) throw new ForbiddenException();
        var ticket = await store.FindTicketAsync(request.Id, cancellationToken);
        if (ticket is null) throw new NotFoundException();
        var staffSide = SupportRules.IsStaffSide(caller) && ticket.CustomerUserId != caller.UserId;
        if (!staffSide && ticket.CustomerUserId != caller.UserId) throw new NotFoundException();
        var conversation = await store.FindConversationForTicketAsync(ticket.Id, cancellationToken) ?? throw new NotFoundException();
        var limit = Math.Clamp(request.MessageLimit ?? 50, 1, 100);
        var (messages, _) = await store.ListMessagesAsync(conversation.Id, request.MessageCursor, true, limit, staffSide, cancellationToken);
        var dtos = new List<MessageDto>(messages.Count);
        foreach (var m in messages) dtos.Add(await SupportRules.ToDtoAsync(m, caller.UserId, files, cancellationToken));
        var next = messages.Count == limit && messages.Count > 0 ? messages[^1].Id.ToString() : null;
        var ticketDto = await SupportRules.ToTicketDtoAsync(store, ticket, conversation, caller.UserId, staffSide, cancellationToken);
        return new TicketDetailDto(ticketDto, new CursorPage<MessageDto>(dtos, next, limit), ticket.Status == SupportTicketStatus.Closed ? [] : ["reply"]);
    }
}

// ---------------------------------------------------------------------------------------------
// Conversations and messages
// ---------------------------------------------------------------------------------------------

public sealed record ListConversationsQuery(IReadOnlyList<string>? Type, bool? UnreadOnly, string? Sort, int PageIndex, int PageSize)
    : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<ConversationDto>>;

public sealed class ListConversationsHandler(IAfterSalesStore store, ICallerContextAccessor callers) : IRequestHandler<ListConversationsQuery, PaginatedResponse<ConversationDto>>
{
    public async Task<PaginatedResponse<ConversationDto>> Handle(ListConversationsQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ConversationRead)) throw new ForbiddenException();
        if (request.PageIndex < 1 || request.PageSize is < 1 or > 100) throw new BusinessRuleException(ErrorCodes.ValidationError);
        var staffSide = SupportRules.IsStaffSide(caller);
        var sort = string.IsNullOrWhiteSpace(request.Sort) ? "-lastMessageAt" : request.Sort;
        Guid[]? companies = !staffSide && caller.ActiveCompanyId is { } cid ? [cid] : null;
        var (rows, total) = await store.ListConversationsAsync(
            staffSide ? null : caller.UserId, staffSide ? null : caller.UserId, companies,
            request.Type ?? [], request.UnreadOnly == true, sort, request.PageIndex, request.PageSize, !staffSide, cancellationToken);
        var data = new List<ConversationDto>(rows.Count);
        foreach (var c in rows) data.Add(await SupportRules.ToConversationDtoAsync(store, c, caller.UserId, staffSide, cancellationToken));
        return new PaginatedResponse<ConversationDto>(request.PageIndex, request.PageSize, total, data);
    }
}

public sealed record StartConversationCommand(string? Type, string? Subject, Guid? OrderId, Guid? QuotationRequestId, Guid? ParticipantCompanyId, string? FirstMessage)
    : IRequireAuthenticatedCaller, IRequest<ConversationStartResult>;

public sealed class StartConversationHandler(IAfterSalesStore store, ICallerContextAccessor callers)
    : IRequestHandler<StartConversationCommand, ConversationStartResult>
{
    public async Task<ConversationStartResult> Handle(StartConversationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ConversationWrite)) throw new ForbiddenException();
        if (!Enum.TryParse<ConversationType>(request.Type ?? "Support", true, out var type) || !Enum.IsDefined(type))
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (string.IsNullOrWhiteSpace(request.FirstMessage) || request.FirstMessage.Trim().Length is < 1 or > 5000)
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (request.Subject is { Length: > 200 }) throw new BusinessRuleException(ErrorCodes.ValidationError);

        var staffSide = SupportRules.IsStaffSide(caller);
        Guid customerUserId;
        Guid? companyId = null;
        Guid? counterpartyUserId = null;

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var now = await store.GetTransactionNowAsync(cancellationToken);

        if (type == ConversationType.Support)
        {
            if (staffSide) throw new ForbiddenException();
            if (request.OrderId is not null || request.QuotationRequestId is not null) throw new BusinessRuleException(ErrorCodes.ValidationError);
            customerUserId = caller.UserId;
        }
        else if (type == ConversationType.Order || type == ConversationType.Vendor)
        {
            if (request.OrderId is not { } orderId) throw new BusinessRuleException(ErrorCodes.ValidationError);
            var order = await store.FindOrderAsync(orderId, cancellationToken);
            if (order is null) throw new NotFoundException();
            var vendorOrders = await store.ListVendorOrdersAsync(orderId, cancellationToken);
            var vendorCompanies = vendorOrders.Select(v => v.CompanyId).Distinct().ToArray();
            if (type == ConversationType.Vendor)
            {
                if (request.ParticipantCompanyId is not { } vc || !vendorCompanies.Contains(vc)) throw new NotFoundException();
                if (!await store.UserBelongsToCompanyAsync(caller.UserId, vc, cancellationToken)) throw new NotFoundException();
                customerUserId = order.CustomerUserId;
                companyId = vc;
                counterpartyUserId = caller.UserId;
            }
            else
            {
                if (order.CustomerUserId != caller.UserId) throw new NotFoundException();
                var chosen = request.ParticipantCompanyId ?? vendorCompanies.FirstOrDefault();
                if (chosen == Guid.Empty || !vendorCompanies.Contains(chosen)) throw new NotFoundException();
                customerUserId = caller.UserId;
                companyId = chosen;
                counterpartyUserId = await store.FindCompanyOwnerUserIdAsync(chosen, cancellationToken);
            }
        }
        else
        {
            if (request.QuotationRequestId is not { } quotationId || request.OrderId is not null) throw new BusinessRuleException(ErrorCodes.ValidationError);
            var quotation = await store.FindQuotationRequestAsync(quotationId, cancellationToken);
            if (quotation is null || quotation.CustomerUserId != caller.UserId) throw new NotFoundException();
            var recipientCompanies = await store.ListQuotationRecipientCompaniesAsync(quotationId, cancellationToken);
            var chosen = request.ParticipantCompanyId ?? recipientCompanies.FirstOrDefault();
            if (chosen == Guid.Empty || !recipientCompanies.Contains(chosen)) throw new NotFoundException();
            customerUserId = caller.UserId;
            companyId = chosen;
            counterpartyUserId = await store.FindCompanyOwnerUserIdAsync(chosen, cancellationToken);
        }

        var existing = await store.FindOpenContextConversationAsync(customerUserId, type.ToString(), request.OrderId, request.QuotationRequestId, cancellationToken);
        if (existing is not null)
        {
            var existingDto = await SupportRules.ToConversationDtoAsync(store, existing, caller.UserId, SupportRules.IsStaffSide(caller), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new ConversationStartResult(existingDto, false);
        }

        var conversation = Conversation.Create(type, null, request.OrderId, request.QuotationRequestId, customerUserId, companyId, counterpartyUserId, request.Subject, now);
        await store.AddConversationAsync(conversation, cancellationToken);
        var message = Message.Create(conversation.Id, caller.UserId, request.FirstMessage, "[]", false, null, null, now);
        await store.AddMessageAsync(message, cancellationToken);
        conversation.AcceptMessage(caller.UserId, caller.UserId == customerUserId, staffSide && caller.UserId != customerUserId, false, message.Body, now);
        await store.AddAuditAsync(AuditLog.Record("ConversationStarted", nameof(Conversation), conversation.Id.ToString(), now, caller.UserId), cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
        var dto = await SupportRules.ToConversationDtoAsync(store, conversation, caller.UserId, false, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ConversationStartResult(dto, true);
    }
}

public sealed record ListMessagesQuery(Guid Id, Guid? Cursor, int? Limit, string? Direction) : IRequireAuthenticatedCaller, IRequest<CursorPage<MessageDto>>;

public sealed class ListMessagesHandler(IAfterSalesStore store, IFileAssetStore files, ICallerContextAccessor callers)
    : IRequestHandler<ListMessagesQuery, CursorPage<MessageDto>>
{
    public async Task<CursorPage<MessageDto>> Handle(ListMessagesQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ConversationRead)) throw new ForbiddenException();
        var conversation = await store.FindConversationAsync(request.Id, cancellationToken);
        if (conversation is null || !await SupportRules.CanAccessAsync(store, conversation, caller, cancellationToken))
            throw new NotFoundException();
        var staffSide = SupportRules.IsStaffSide(caller) && conversation.CustomerUserId != caller.UserId;
        var limit = Math.Clamp(request.Limit ?? 30, 1, 100);
        var newer = string.Equals(request.Direction, "newer", StringComparison.OrdinalIgnoreCase);
        var (messages, _) = await store.ListMessagesAsync(conversation.Id, request.Cursor, !newer, limit, staffSide, cancellationToken);
        var dtos = new List<MessageDto>(messages.Count);
        foreach (var m in messages) dtos.Add(await SupportRules.ToDtoAsync(m, caller.UserId, files, cancellationToken));
        var next = messages.Count == limit && messages.Count > 0 ? messages[^1].Id.ToString() : null;
        return new CursorPage<MessageDto>(dtos, next, limit);
    }
}

public sealed record SendMessageCommand(Guid Id, string? Body, IReadOnlyList<Guid>? Attachments, bool IsInternal, string? IdempotencyKey)
    : IRequireAuthenticatedCaller, IRequest<SendMessageResult>;

public sealed class SendMessageHandler(IAfterSalesStore store, IFileAssetStore files, IAfterSalesSettings settings, ICallerContextAccessor callers)
    : IRequestHandler<SendMessageCommand, SendMessageResult>
{
    public async Task<SendMessageResult> Handle(SendMessageCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ConversationWrite)) throw new ForbiddenException();
        var staffSide = SupportRules.IsStaffSide(caller);
        if (request.IsInternal && !staffSide) throw new ForbiddenException();
        var normalizedBody = Message.NormalizeBody(request.Body);
        await AfterSalesSupport.ValidateOwnedFilesAsync(files, request.Attachments, caller.UserId, 5, cancellationToken);
        var clientKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();
        if (clientKey is { Length: > 100 }) throw new BusinessRuleException(ErrorCodes.ValidationError);

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var conversation = await store.LockConversationAsync(request.Id, cancellationToken);
        if (conversation is null || !await SupportRules.CanAccessAsync(store, conversation, caller, cancellationToken))
            throw new NotFoundException();

        // The key is scoped to (conversation, sender) and the hash covers the body and the
        // internal-note flag, so the same key from another sender or for another payload never
        // replays or leaks a message (for example a staff internal note).
        var body = normalizedBody;
        var requestHash = Message.ComputeRequestHash(body, request.IsInternal);
        if (clientKey is not null)
        {
            var existing = await store.FindMessageByClientKeyAsync(conversation.Id, caller.UserId, clientKey, cancellationToken);
            if (existing is not null)
            {
                if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
                    throw new BusinessRuleException(ErrorCodes.Conflict);
                await transaction.CommitAsync(cancellationToken);
                return new SendMessageResult(await SupportRules.ToDtoAsync(existing, caller.UserId, files, cancellationToken), false);
            }
        }

        var now = await store.GetTransactionNowAsync(cancellationToken);
        if (settings.DuplicateMessageWindowSeconds >= 0
            && await store.HasRecentDuplicateMessageAsync(conversation.Id, caller.UserId, body, now.AddSeconds(-settings.DuplicateMessageWindowSeconds), cancellationToken))
            throw new BusinessRuleException(ErrorCodes.RateLimited);
        if (conversation.Status == ConversationStatus.Closed) throw new BusinessRuleException(ErrorCodes.MessageTicketClosed);

        SupportTicket? ticket = null;
        if (conversation.SupportTicketId is { } ticketId)
        {
            ticket = await store.LockTicketAsync(ticketId, cancellationToken) ?? throw new NotFoundException();
            if (ticket.Status == SupportTicketStatus.Closed && !request.IsInternal)
                throw new BusinessRuleException(ErrorCodes.MessageTicketClosed);
        }

        var fromCustomer = caller.UserId == conversation.CustomerUserId;
        var fromStaff = staffSide && !fromCustomer;
        var message = Message.Create(conversation.Id, caller.UserId, body, AfterSalesSupport.SerializeGuids(request.Attachments), request.IsInternal, clientKey, requestHash, now);
        await store.AddMessageAsync(message, cancellationToken);
        conversation.AcceptMessage(caller.UserId, fromCustomer, fromStaff, request.IsInternal, message.Body, now);
        ticket?.ApplyReply(fromCustomer, request.IsInternal, now);
        await store.AddAuditAsync(AuditLog.Record("MessageSent", nameof(Conversation), conversation.Id.ToString(), now, caller.UserId,
            data: JsonSerializer.Serialize(new { internalNote = request.IsInternal })), cancellationToken);

        if (!request.IsInternal)
        {
            if (fromStaff)
            {
                await store.AddNotificationAsync(Notification.Create(conversation.CustomerUserId, "SupportReply", "رد من الدعم", "Support reply",
                    "لديك رد جديد على محادثتك.", "You have a new reply in your conversation.", now, "/conversations/" + conversation.Id), cancellationToken);
            }
            else if (conversation.Type == ConversationType.Support)
            {
                foreach (var adminId in await store.ListAdminUserIdsAsync(cancellationToken))
                {
                    await store.AddNotificationAsync(Notification.Create(adminId, "SupportReply", "رسالة دعم جديدة", "New support message",
                        "وصلت رسالة جديدة من العميل.", "A customer sent a new message.", now, "/admin/support/tickets/" + ticket?.Id), cancellationToken);
                }
            }
        }

        await store.SaveChangesAsync(cancellationToken);
        var dto = await SupportRules.ToDtoAsync(message, caller.UserId, files, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new SendMessageResult(dto, true);
    }
}

public sealed record MarkConversationReadCommand(Guid Id) : IRequireAuthenticatedCaller, IRequest<ConversationDto>;

/// <summary>Marks the caller's own side of a conversation read. Locks the conversation row so a
/// concurrent message cannot lose an unread increment (INV-65).</summary>
public sealed class MarkConversationReadHandler(IAfterSalesStore store, ICallerContextAccessor callers)
    : IRequestHandler<MarkConversationReadCommand, ConversationDto>
{
    public async Task<ConversationDto> Handle(MarkConversationReadCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.ConversationRead)) throw new ForbiddenException();
        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var conversation = await store.LockConversationAsync(request.Id, cancellationToken);
        if (conversation is null || !await SupportRules.CanAccessAsync(store, conversation, caller, cancellationToken))
            throw new NotFoundException();
        var staffSide = SupportRules.IsStaffSide(caller) && conversation.CustomerUserId != caller.UserId;
        var now = await store.GetTransactionNowAsync(cancellationToken);
        conversation.MarkRead(caller.UserId, staffSide, now);
        await store.SaveChangesAsync(cancellationToken);
        var dto = await SupportRules.ToConversationDtoAsync(store, conversation, caller.UserId, staffSide, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return dto;
    }
}
