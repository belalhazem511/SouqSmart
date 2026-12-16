using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SouqSmart.API.Security.RateLimiting;
using SouqSmart.Application.Features.Quotations;

namespace SouqSmart.API.Controllers;

/// <summary>
/// The quoted-offer PDF route. With a session it returns a short-lived signed link (so the link,
/// not the session, is the capability for the download); with a valid `token` it streams the PDF.
/// Nothing is stored and the document is not an invoice. Authorization is never delegated to the
/// URL alone: the signed token is verified in constant time and the owner is re-checked every call.
/// </summary>
[ApiController]
[Route("api/v1/quotation-offers")]
public sealed class QuotationOffersPdfController(IMediator mediator) : ControllerBase
{
    [HttpGet("{id:guid}/pdf")]
    [EnableRateLimiting(RateLimitPolicies.QuotationPdf)]
    public async Task<IActionResult> Pdf(
        Guid id,
        [FromQuery] string? token,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(token))
        {
            var file = await mediator.Send(new DownloadQuotationOfferPdfQuery(id, token), cancellationToken);
            Response.Headers.CacheControl = "no-store";
            return File(file.Content, "application/pdf", file.FileName);
        }

        var link = await mediator.Send(new GetQuotationOfferPdfLinkQuery(id), cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Ok(link);
    }
}
