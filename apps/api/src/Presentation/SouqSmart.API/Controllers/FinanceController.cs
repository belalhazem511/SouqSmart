using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Finance;

namespace SouqSmart.API.Controllers;

/// <summary>`/vendor/settlements` and `/vendor/transactions`: the caller's active company only.</summary>
[ApiController]
[Authorize]
[Route("api/v1/vendor")]
public sealed class VendorFinanceController(IMediator mediator) : ControllerBase
{
    [HttpGet("settlements")]
    public async Task<ActionResult<PaginatedResponse<SettlementDto>>> Settlements(
        [FromQuery] string? status,
        [FromQuery] DateOnly? periodFrom,
        [FromQuery] DateOnly? periodTo,
        [FromQuery] string? sort,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListVendorSettlementsQuery(status, periodFrom, periodTo, sort ?? "period:desc", pageIndex, pageSize),
            cancellationToken));

    [HttpGet("transactions")]
    public async Task<ActionResult<PaginatedResponse<FinancialTransactionDto>>> Transactions(
        [FromQuery] string? type,
        [FromQuery] DateTimeOffset? periodFrom,
        [FromQuery] DateTimeOffset? periodTo,
        [FromQuery] Guid? orderId,
        [FromQuery] Guid? settlementId,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListVendorTransactionsQuery(type, periodFrom, periodTo, orderId, settlementId, pageIndex, pageSize),
            cancellationToken));
}

/// <summary>`/admin/payments` and `/admin/settlements`. Confirmation of a manual transfer needs `admin.finance.write`.</summary>
[ApiController]
[Authorize]
[Route("api/v1/admin")]
public sealed class AdminFinanceController(IMediator mediator) : ControllerBase
{
    [HttpGet("payments")]
    public async Task<ActionResult<PaginatedResponse<PaymentAdminDto>>> Payments(
        [FromQuery] string? status,
        [FromQuery] string? method,
        [FromQuery] Guid? orderId,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListAdminPaymentsQuery(status, method, orderId, pageIndex, pageSize),
            cancellationToken));

    [HttpPost("payments/{id:guid}/confirm")]
    [EnableRateLimiting(RateLimitPolicies.PaymentWrite)]
    public async Task<ActionResult<PaymentDto>> ConfirmTransfer(Guid id, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new ConfirmTransferCommand(id), cancellationToken));

    [HttpGet("settlements")]
    public async Task<ActionResult<PaginatedResponse<SettlementDto>>> Settlements(
        [FromQuery] Guid? companyId,
        [FromQuery] string? status,
        [FromQuery] DateOnly? periodFrom,
        [FromQuery] DateOnly? periodTo,
        [FromQuery] string? sort,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(
            new ListAdminSettlementsQuery(companyId, status, periodFrom, periodTo, sort ?? "period:desc", pageIndex, pageSize),
            cancellationToken));

    [HttpPost("settlements")]
    [EnableRateLimiting(RateLimitPolicies.PaymentWrite)]
    public async Task<ActionResult<SettlementDto>> CreateSettlement(
        CreateSettlementRequest request,
        CancellationToken cancellationToken) =>
        StatusCode(
            StatusCodes.Status201Created,
            await mediator.Send(
                new CreateSettlementCommand(request.CompanyId, request.PeriodFrom, request.PeriodTo),
                cancellationToken));
}

public sealed record CreateSettlementRequest(Guid CompanyId, DateOnly PeriodFrom, DateOnly PeriodTo);
