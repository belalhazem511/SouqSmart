using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Localization;

namespace SouqSmart.API.Middlewares;

/// <summary>
/// Fallback for an unmatched route. G-01: this now returns the same <see cref="ErrorResponse"/>
/// envelope as every other error, with <c>ROUTE_NOT_FOUND</c>, instead of the earlier
/// Express-style body.
/// </summary>
public static class RouteNotFoundHandler
{
    public static Task HandleAsync(HttpContext context)
    {
        var locale = ErrorMessages.ResolveLocale(
            context.Request.Headers.AcceptLanguage.FirstOrDefault()
            ?? context.Request.Headers["x-locale"].FirstOrDefault());

        context.Response.StatusCode = StatusCodes.Status404NotFound;
        context.Response.ContentType = "application/json; charset=utf-8";

        return context.Response.WriteAsJsonAsync(new ErrorResponse
        {
            StatusCode = StatusCodes.Status404NotFound,
            Code = ErrorCodes.RouteNotFound,
            ErrorMessage = ErrorMessages.Get(ErrorCodes.RouteNotFound, locale),
        });
    }
}
