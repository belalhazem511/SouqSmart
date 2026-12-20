using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.AfterSales;
using SouqSmart.Application.Features.Support;

namespace SouqSmart.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/returns")]
public sealed class ReturnsController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.InstallationCreate)]
    public async Task<ActionResult<ReturnDetailDto>> Create(CreateReturnRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CreateReturnCommand(
            request.OrderId,
            (request.Items ?? []).Select(i => new CreateReturnItemInput(i.OrderItemId, i.Quantity, i.Reason, i.Note, i.Condition)).ToArray(),
            request.EvidenceFileAssetIds, request.PreferredResolution, request.PickupAddressId), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    public async Task<ActionResult<ReturnDetailDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetReturnQuery(id), cancellationToken));

    [HttpPost("{id:guid}/cancel")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    public async Task<ActionResult<ReturnDetailDto>> Cancel(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CancelReturnCommand(id), cancellationToken));

    [HttpPost("{id:guid}/ship")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    public async Task<ActionResult<ReturnDetailDto>> Ship(Guid id, ShipReturnRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ShipReturnCommand(id, request.Carrier, request.TrackingReference), cancellationToken));
}

public sealed record ShipReturnRequest(string? Carrier, string? TrackingReference);
public sealed record CreateReturnItemRequest(Guid OrderItemId, int Quantity, string? Reason, string? Note, string? Condition);

[ApiController]
[Authorize]
[Route("api/v1/admin/returns")]
public sealed class AdminReturnsController(IMediator mediator) : ControllerBase
{
    [HttpPost("{id:guid}/approve")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    public async Task<ActionResult<ReturnDetailDto>> Approve(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ApproveReturnCommand(id), cancellationToken));

    [HttpPost("{id:guid}/reject")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    public async Task<ActionResult<ReturnDetailDto>> Reject(Guid id, RejectReturnRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new RejectReturnCommand(id, request.Reason), cancellationToken));

    [HttpPost("{id:guid}/receive")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    public async Task<ActionResult<ReturnDetailDto>> Receive(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ReceiveReturnCommand(id), cancellationToken));

    [HttpPost("{id:guid}/inspect")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    public async Task<ActionResult<ReturnDetailDto>> Inspect(Guid id, InspectReturnRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new InspectReturnCommand(id, request.Condition, request.Accepted, request.Reason), cancellationToken));
}

public sealed record RejectReturnRequest(string? Reason);
public sealed record InspectReturnRequest(string? Condition, bool? Accepted, string? Reason);
public sealed record CreateReturnRequest(Guid OrderId, IReadOnlyList<CreateReturnItemRequest>? Items, IReadOnlyList<Guid>? EvidenceFileAssetIds, string? PreferredResolution, Guid? PickupAddressId);

[ApiController]
[Authorize]
[Route("api/v1/warranties")]
public sealed class WarrantiesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    public async Task<ActionResult<PaginatedResponse<WarrantyDto>>> List(
        [FromQuery] string[]? status, [FromQuery] Guid? productId, [FromQuery] string? sort,
        [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(new ListWarrantiesQuery(status ?? [], productId, sort, pageIndex, pageSize), cancellationToken));
}

[ApiController]
[Authorize]
[Route("api/v1/reviews")]
public sealed class ReviewsController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.InstallationCreate)]
    public async Task<ActionResult<ReviewDto>> Create(CreateReviewRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await mediator.Send(new CreateReviewCommand(
            request.OrderItemId, request.Rating, request.Title, request.Body, request.MediaFileAssetIds, request.ReviewCompany), cancellationToken));

    [HttpPatch("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.InstallationWrite)]
    public async Task<ActionResult<ReviewDto>> Update(Guid id, UpdateReviewRequest request, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new UpdateReviewCommand(id, request.Rating, request.Title, request.Body, request.MediaFileAssetIds), cancellationToken));

    [HttpGet("/api/v1/products/{productId:guid}/reviews")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.CatalogRead)]
    public async Task<ActionResult<ReviewCursorPage<PublicReviewDto>>> ListProduct(
        Guid productId, [FromQuery] int? rating, [FromQuery] string? sort, [FromQuery] string? cursor,
        [FromQuery] int? limit, [FromQuery] bool? withMedia, CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(new ListProductReviewsQuery(productId, rating, sort, cursor, limit, withMedia), cancellationToken));

    [HttpGet("/api/v1/companies/{companyId:guid}/reviews")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.CatalogRead)]
    public async Task<ActionResult<ReviewCursorPage<CompanyReviewDto>>> ListCompany(
        Guid companyId, [FromQuery] int? rating, [FromQuery] string? sort, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(new ListCompanyReviewsQuery(companyId, rating, sort, cursor, limit), cancellationToken));
}

public sealed record CreateReviewRequest(Guid OrderItemId, int Rating, string? Title, string? Body, IReadOnlyList<Guid>? MediaFileAssetIds, bool ReviewCompany);
public sealed record UpdateReviewRequest(int? Rating, string? Title, string? Body, IReadOnlyList<Guid>? MediaFileAssetIds);

[ApiController]
[Authorize]
[Route("api/v1/support/tickets")]
public sealed class SupportTicketsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    public async Task<ActionResult<PaginatedResponse<TicketDto>>> List(
        [FromQuery] string[]? status, [FromQuery] string[]? category, [FromQuery] DateTimeOffset? createdFrom, [FromQuery] DateTimeOffset? createdTo,
        [FromQuery] string? sort, [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(new ListTicketsQuery(status ?? [], category ?? [], createdFrom, createdTo, sort, pageIndex, pageSize), cancellationToken));

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.SupportTicketCreate)]
    public async Task<ActionResult<TicketDetailDto>> Create(CreateTicketRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await mediator.Send(new CreateTicketCommand(
            request.Subject, request.Category, request.Description, request.OrderId, request.Attachments, request.Priority), cancellationToken));

    [HttpGet("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    public async Task<ActionResult<TicketDetailDto>> Get(Guid id, [FromQuery] Guid? messageCursor, [FromQuery] int? messageLimit, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetTicketQuery(id, messageCursor, messageLimit), cancellationToken));
}

public sealed record CreateTicketRequest(string? Subject, string? Category, string? Description, Guid? OrderId, IReadOnlyList<Guid>? Attachments, string? Priority);

[ApiController]
[Authorize]
[Route("api/v1/conversations")]
public sealed class ConversationsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    public async Task<ActionResult<PaginatedResponse<ConversationDto>>> List(
        [FromQuery] string[]? type, [FromQuery] bool? unreadOnly, [FromQuery] string? sort,
        [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(new ListConversationsQuery(type ?? [], unreadOnly, sort, pageIndex, pageSize), cancellationToken));

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.InstallationCreate)]
    public async Task<ActionResult<ConversationDto>> Start(StartConversationRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new StartConversationCommand(
            request.Type, request.Subject, request.OrderId, request.QuotationRequestId, request.ParticipantCompanyId, request.FirstMessage), cancellationToken);
        return result.Created ? StatusCode(StatusCodes.Status201Created, result.Conversation) : Ok(result.Conversation);
    }

    [HttpGet("{id:guid}/messages")]
    [EnableRateLimiting(RateLimitPolicies.AuthenticatedWrite)]
    public async Task<ActionResult<CursorPage<MessageDto>>> ListMessages(Guid id, [FromQuery] Guid? cursor, [FromQuery] int? limit, [FromQuery] string? direction, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ListMessagesQuery(id, cursor, limit, direction), cancellationToken));

    [HttpPost("{id:guid}/messages")]
    [EnableRateLimiting(RateLimitPolicies.MessageWrite)]
    public async Task<ActionResult<MessageDto>> Send(Guid id, SendMessageRequest request, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SendMessageCommand(id, request.Body, request.Attachments, request.IsInternal, idempotencyKey), cancellationToken);
        return result.Created ? StatusCode(StatusCodes.Status201Created, result.Message) : Ok(result.Message);
    }

    [HttpPost("{id:guid}/read")]
    [EnableRateLimiting(RateLimitPolicies.MessageWrite)]
    public async Task<ActionResult<ConversationDto>> MarkRead(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new MarkConversationReadCommand(id), cancellationToken));
}

public sealed record StartConversationRequest(string? Type, string? Subject, Guid? OrderId, Guid? QuotationRequestId, Guid? ParticipantCompanyId, string? FirstMessage);
public sealed record SendMessageRequest(string? Body, IReadOnlyList<Guid>? Attachments, bool IsInternal);
