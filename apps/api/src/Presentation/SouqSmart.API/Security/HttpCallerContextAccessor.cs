using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.API.Security;

/// <summary>
/// The caller is put in <c>HttpContext.Items</c> by the session authentication handler and
/// read from there by the MediatR authorization behavior, so both see the same identity
/// for the whole request.
/// </summary>
public sealed class HttpCallerContextAccessor(IHttpContextAccessor accessor) : ICallerContextAccessor
{
    private const string ItemKey = "souqsmart.caller";

    public CallerContext? Caller
    {
        get => accessor.HttpContext?.Items[ItemKey] as CallerContext;
        set
        {
            if (accessor.HttpContext is { } context)
            {
                context.Items[ItemKey] = value;
            }
        }
    }
}
