using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Features.Finance;

namespace SouqSmart.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/payments")]
public sealed class PaymentsController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.PaymentWrite)]
    public async Task<ActionResult<PaymentAttemptDto>> Initiate(
        InitiatePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var dto = await mediator.Send(
            new InitiatePaymentCommand(
                request.OrderId,
                request.PaymentGroupId,
                request.Method,
                request.ExpectedAmount,
                idempotencyKey ?? string.Empty),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, dto);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PaymentDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new GetPaymentQuery(id), cancellationToken));

    [HttpPost("{id:guid}/retry")]
    [EnableRateLimiting(RateLimitPolicies.PaymentWrite)]
    public async Task<ActionResult<PaymentAttemptDto>> Retry(
        Guid id,
        RetryPaymentRequest? request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var dto = await mediator.Send(
            new RetryPaymentCommand(id, request?.Method, idempotencyKey ?? string.Empty),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, dto);
    }

    [HttpPost("{id:guid}/transfer-proof")]
    [EnableRateLimiting(RateLimitPolicies.PaymentWrite)]
    public async Task<ActionResult<TransferProofDto>> SubmitTransferProof(
        Guid id,
        SubmitTransferProofRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var dto = await mediator.Send(
            new SubmitTransferProofCommand(
                id,
                request.FileAssetId,
                request.TransferReference,
                request.TransferDate,
                request.DeclaredAmount,
                request.SenderBankName,
                idempotencyKey ?? string.Empty),
            cancellationToken);

        return StatusCode(StatusCodes.Status202Accepted, dto);
    }
}

public sealed record InitiatePaymentRequest(
    Guid OrderId,
    Guid? PaymentGroupId,
    string Method,
    decimal? ExpectedAmount);

public sealed record RetryPaymentRequest(string? Method);

public sealed record SubmitTransferProofRequest(
    Guid? FileAssetId,
    string TransferReference,
    DateOnly TransferDate,
    decimal DeclaredAmount,
    string? SenderBankName);
