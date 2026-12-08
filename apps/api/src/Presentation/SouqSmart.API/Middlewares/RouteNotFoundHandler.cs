namespace SouqSmart.API.Middlewares;

/// <summary>
/// Preserves the existing 404 body (<c>{"message":"Cannot GET /api/v1/nope",
/// "error":"Not Found","statusCode":404}</c>) instead of ASP.NET Core's empty 404.
/// </summary>
public static class RouteNotFoundHandler
{
    public static Task HandleAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        context.Response.ContentType = "application/json; charset=utf-8";

        return context.Response.WriteAsJsonAsync(new
        {
            message = $"Cannot {context.Request.Method} {context.Request.Path}",
            error = "Not Found",
            statusCode = StatusCodes.Status404NotFound,
        });
    }
}
