using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Quotations;

public sealed record QuotationPdfFile(byte[] Content, string FileName);

/// <summary>
/// HMAC-signed, short-lived capability bound to the offer and to the viewer it was issued for.
/// Verification is constant-time; the caller re-checks the viewer's ownership/assignment in the DB.
/// </summary>
internal static class QuotationPdfToken
{
    public static string Sign(Guid offerId, long expiresUnix, string audience, string secret)
    {
        var payload = offerId.ToString("N") + "|" + expiresUnix.ToString(CultureInfo.InvariantCulture) + "|" + audience;
        var payloadPart = Base64Url(Encoding.UTF8.GetBytes(payload));
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.ASCII.GetBytes(payloadPart));
        return payloadPart + "." + Base64Url(signature);
    }

    public static string? TryVerify(string? token, Guid offerId, string secret, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var parts = token.Split('.');
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0) return null;

        byte[] provided;
        try
        {
            provided = FromBase64Url(parts[1]);
        }
        catch (FormatException)
        {
            return null;
        }

        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.ASCII.GetBytes(parts[0]));
        if (provided.Length != expected.Length || !CryptographicOperations.FixedTimeEquals(expected, provided)) return null;

        string payload;
        try
        {
            payload = Encoding.UTF8.GetString(FromBase64Url(parts[0]));
        }
        catch (FormatException)
        {
            return null;
        }

        var fields = payload.Split('|');
        if (fields.Length != 3) return null;
        if (!Guid.TryParseExact(fields[0], "N", out var signedOffer) || signedOffer != offerId) return null;
        if (!long.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var expiresUnix)) return null;
        if (now.ToUnixTimeSeconds() >= expiresUnix) return null;
        return fields[2];
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromBase64Url(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded += (padded.Length % 4) switch { 2 => "==", 3 => "=", 1 => throw new FormatException(), _ => string.Empty };
        return Convert.FromBase64String(padded);
    }
}

/// <summary>Minimal hand-written PDF 1.4 writer: no dependency, ASCII/English text only, never an invoice.</summary>
internal static class QuotationPdfDocument
{
    public static byte[] Render(
        string requestNumber,
        string status,
        QuotationOfferStatus offerStatus,
        int version,
        string companyName,
        string propertyType,
        string city,
        string governorate,
        IReadOnlyList<(int Quantity, string Description, decimal UnitPrice, decimal LineTotal)> lines,
        decimal subtotal,
        decimal discount,
        decimal shipping,
        decimal total,
        string currency,
        DateTimeOffset validUntil,
        int? deliveryDays)
    {
        var text = new List<string>
        {
            "QUOTATION OFFER - NOT A TAX INVOICE",
            string.Empty,
            "Reference: " + requestNumber + "   Offer version: " + version + "   Status: " + offerStatus,
            "Company: " + companyName,
            "Property type: " + propertyType + "   Area: " + city + ", " + governorate,
            "Valid until: " + validUntil.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        };
        if (deliveryDays is { } days) text.Add("Delivery (days): " + days);
        text.Add(string.Empty);
        text.Add("Items:");
        foreach (var line in lines)
        {
            text.Add(Format(line.Quantity, line.Description, line.UnitPrice, line.LineTotal, currency));
        }

        text.Add(string.Empty);
        text.Add("Subtotal: " + Money(subtotal, currency));
        if (discount > 0m) text.Add("Discount: -" + Money(discount, currency));
        if (shipping > 0m) text.Add("Shipping: " + Money(shipping, currency));
        text.Add("Total: " + Money(total, currency));
        text.Add("Tax is not included in this offer.");
        text.Add(string.Empty);
        text.Add("Request status: " + status);
        text.Add("Generated on demand; nothing is stored.");

        var content = new StringBuilder();
        var y = 800;
        foreach (var raw in text)
        {
            var line = Sanitize(raw);
            if (y < 40) break;
            content.Append("BT /F1 10 Tf 50 ").Append(y).Append(" Td (").Append(Escape(line)).Append(") Tj ET\n");
            y -= 14;
        }

        var contentBytes = Encoding.ASCII.GetBytes(content.ToString());
        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Encoding.ASCII.GetBytes("<< /Type /Pages /Kids [3 0 R] /Count 1 >>"),
            Encoding.ASCII.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>"),
            Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"),
            Combine(
                Encoding.ASCII.GetBytes("<< /Length " + contentBytes.Length + " >>\nstream\n"),
                contentBytes,
                Encoding.ASCII.GetBytes("endstream")),
        };

        using var buffer = new MemoryStream();
        void Write(string value)
        {
            var bytes = Encoding.ASCII.GetBytes(value);
            buffer.Write(bytes, 0, bytes.Length);
        }

        Write("%PDF-1.4\n");
        var offsets = new List<long>();
        for (var index = 0; index < objects.Count; index++)
        {
            offsets.Add(buffer.Position);
            Write((index + 1).ToString(CultureInfo.InvariantCulture) + " 0 obj\n");
            buffer.Write(objects[index], 0, objects[index].Length);
            Write("\nendobj\n");
        }

        var xref = buffer.Position;
        Write("xref\n0 " + (objects.Count + 1).ToString(CultureInfo.InvariantCulture) + "\n");
        Write("0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            Write(offset.ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
        }

        Write("trailer\n<< /Size " + (objects.Count + 1).ToString(CultureInfo.InvariantCulture) + " /Root 1 0 R >>\nstartxref\n"
            + xref.ToString(CultureInfo.InvariantCulture) + "\n%%EOF\n");
        return buffer.ToArray();
    }

    private static string Format(int quantity, string description, decimal unitPrice, decimal lineTotal, string currency) =>
        quantity.ToString(CultureInfo.InvariantCulture) + " x " + description + " @ " + unitPrice.ToString("0.00", CultureInfo.InvariantCulture)
        + " = " + lineTotal.ToString("0.00", CultureInfo.InvariantCulture) + " " + currency;

    private static string Money(decimal amount, string currency) =>
        amount.ToString("0.00", CultureInfo.InvariantCulture) + " " + currency;

    private static string Sanitize(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            builder.Append(ch is >= ' ' and <= '~' ? ch : '?');
        }

        var cleaned = builder.ToString();
        return cleaned.Length > 110 ? cleaned[..110] : cleaned;
    }

    private static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    private static byte[] Combine(params byte[][] parts)
    {
        var length = parts.Sum(part => part.Length);
        var result = new byte[length];
        var offset = 0;
        foreach (var part in parts)
        {
            Buffer.BlockCopy(part, 0, result, offset, part.Length);
            offset += part.Length;
        }

        return result;
    }
}

// ---------------------------------------------------------------------------------------------
// GET /quotation-offers/:id/pdf (session mode: returns the short-lived signed link)
// ---------------------------------------------------------------------------------------------

public sealed record GetQuotationOfferPdfLinkQuery(Guid OfferId) : IRequireAuthenticatedCaller, IRequest<QuotationPdfLinkDto>;

public sealed class GetQuotationOfferPdfLinkHandler(
    IQuotationStore store,
    IQuotationSettings settings,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<GetQuotationOfferPdfLinkQuery, QuotationPdfLinkDto>
{
    public async Task<QuotationPdfLinkDto> Handle(GetQuotationOfferPdfLinkQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        var now = clock.GetUtcNow();

        var offer = await store.FindOfferAsync(request.OfferId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        var row = await store.FindRequestAsync(offer.QuotationRequestId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);

        var isAdmin = caller.Has(Permissions.AdminQuotationsManage);
        var isOwner = caller.Has(Permissions.QuotationRead) && row.CustomerUserId == caller.UserId;
        var isVendorCaller = caller.Has(Permissions.VendorQuotationRead) || caller.Has(Permissions.VendorQuotationWrite);
        string? audience = null;
        if (isAdmin)
        {
            audience = "s:" + caller.UserId.ToString("N");
        }
        else if (isOwner)
        {
            audience = "u:" + caller.UserId.ToString("N");
        }
        else if (isVendorCaller && caller.ActiveCompanyId is { } companyId)
        {
            if (offer.CompanyId != companyId) throw new NotFoundException(ErrorCodes.NotFound);
            var recipient = await store.FindRecipientAsync(row.Id, companyId, cancellationToken)
                ?? throw new NotFoundException(ErrorCodes.NotFound);
            _ = recipient;
            audience = "c:" + companyId.ToString("N");
        }
        else if (isVendorCaller)
        {
            throw new ForbiddenException();
        }
        else if (caller.Has(Permissions.QuotationRead))
        {
            throw new NotFoundException(ErrorCodes.NotFound);
        }
        else
        {
            throw new ForbiddenException();
        }

        if (offer.Status == QuotationOfferStatus.Draft)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var secret = settings.PdfSecret;
        if (string.IsNullOrEmpty(secret)) throw new BusinessRuleException(ErrorCodes.StorageNotConfigured);

        var pdf = await QuotationPdfRenderer.RenderAsync(store, row, offer, CancellationToken.None, cancellationToken);
        var expiresAt = now.AddSeconds(settings.PdfTokenTtlSeconds);
        var token = QuotationPdfToken.Sign(offer.Id, expiresAt.ToUnixTimeSeconds(), audience, secret);
        var url = "/api/v1/quotation-offers/" + offer.Id + "/pdf?token=" + Uri.EscapeDataString(token);
        return new QuotationPdfLinkDto(url, expiresAt, pdf.FileName, pdf.Content.LongLength);
    }
}

// ---------------------------------------------------------------------------------------------
// GET /quotation-offers/:id/pdf?token=... (anonymous signed-link mode: streams the PDF)
// ---------------------------------------------------------------------------------------------

public sealed record DownloadQuotationOfferPdfQuery(Guid OfferId, string Token) : IAnonymousRequest, IRequest<QuotationPdfFile>;

public sealed class DownloadQuotationOfferPdfHandler(
    IQuotationStore store,
    IQuotationSettings settings,
    TimeProvider clock) : IRequestHandler<DownloadQuotationOfferPdfQuery, QuotationPdfFile>
{
    public async Task<QuotationPdfFile> Handle(DownloadQuotationOfferPdfQuery request, CancellationToken cancellationToken)
    {
        var secret = settings.PdfSecret;
        if (string.IsNullOrEmpty(secret)) throw new BusinessRuleException(ErrorCodes.StorageNotConfigured);

        var now = clock.GetUtcNow();
        var audience = QuotationPdfToken.TryVerify(request.Token, request.OfferId, secret, now);
        if (audience is null) throw new BusinessRuleException(ErrorCodes.QuotationPdfTokenInvalid);

        var offer = await store.FindOfferAsync(request.OfferId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        var row = await store.FindRequestAsync(offer.QuotationRequestId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);

        // Re-check the capability's owner on every request: a revoked recipient or a request
        // that changed hands never streams, even while the signature is still valid.
        var kind = audience.Length > 2 ? audience[..1] : string.Empty;
        var idPart = audience.Length > 2 ? audience[2..] : string.Empty;
        switch (kind)
        {
            case "u":
                if (!Guid.TryParseExact(idPart, "N", out var userId) || row.CustomerUserId != userId)
                {
                    throw new BusinessRuleException(ErrorCodes.QuotationPdfTokenInvalid);
                }

                break;
            case "c":
                if (!Guid.TryParseExact(idPart, "N", out var companyId))
                {
                    throw new BusinessRuleException(ErrorCodes.QuotationPdfTokenInvalid);
                }

                var recipient = await store.FindRecipientAsync(row.Id, companyId, cancellationToken);
                var company = await store.FindCompanyAsync(companyId, cancellationToken);
                if (recipient is null || company is null || offer.CompanyId != companyId
                    || company.Status != CompanyStatus.Approved)
                {
                    throw new BusinessRuleException(ErrorCodes.QuotationPdfTokenInvalid);
                }

                break;
            case "s":
                // Staff link: the admin permission and 2FA were checked when the link was issued.
                break;
            default:
                throw new BusinessRuleException(ErrorCodes.QuotationPdfTokenInvalid);
        }

        if (offer.Status == QuotationOfferStatus.Draft)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        return await QuotationPdfRenderer.RenderAsync(store, row, offer, CancellationToken.None, cancellationToken);
    }
}

internal static class QuotationPdfRenderer
{
    public static async Task<QuotationPdfFile> RenderAsync(
        IQuotationStore store,
        SouqSmart.Domain.Entities.QuotationRequest row,
        SouqSmart.Domain.Entities.QuotationOffer offer,
        CancellationToken none,
        CancellationToken cancellationToken)
    {
        _ = none;
        var items = await store.ListOfferItemsAsync(offer.Id, cancellationToken);
        var company = await store.FindCompanyAsync(offer.CompanyId, cancellationToken);
        var propertyType = await store.FindPropertyTypeAsync(row.PropertyTypeId, cancellationToken);
        var lines = items.Select(item => (item.Quantity, item.DescriptionEn, item.UnitPrice, item.LineTotal)).ToArray();
        var bytes = QuotationPdfDocument.Render(
            row.RequestNumber,
            row.Status.ToString(),
            offer.Status,
            offer.Version,
            company?.DisplayNameEn ?? string.Empty,
            propertyType?.NameEn ?? string.Empty,
            row.City,
            row.Governorate,
            lines,
            offer.Subtotal,
            offer.DiscountTotal,
            offer.ShippingTotal,
            offer.TotalAmount,
            offer.Currency,
            offer.ValidUntil,
            offer.DeliveryDays);
        var safeReference = row.RequestNumber.Replace(' ', '-');
        return new QuotationPdfFile(bytes, "quotation-offer-" + safeReference + "-v" + offer.Version + ".pdf");
    }
}
