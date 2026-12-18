using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Exceptions;

/// <summary>
/// Base class for expected, business-level failures. The global exception
/// middleware turns these into the shared <c>ErrorResponse</c> envelope.
/// </summary>
public class AppException : Exception
{
    public AppException(string code, params object?[] args)
        : base(ErrorMessages.Get(code, "en", args))
    {
        Code = code;
        Args = args;
    }

    public string Code { get; }

    public object?[] Args { get; }

    /// <summary>Optional structured detail (e.g. existing id or searched area) returned in the error envelope.</summary>
    public string? Detail { get; init; }
}
