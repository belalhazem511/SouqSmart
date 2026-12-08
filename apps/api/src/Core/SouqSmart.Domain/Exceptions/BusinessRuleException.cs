namespace SouqSmart.Domain.Exceptions;

/// <summary>
/// An expected failure with a specific error code (for example `EMAIL_ALREADY_REGISTERED`).
/// The global middleware maps the base type by exception class, so this type keeps the
/// documented code instead of falling back to `BAD_REQUEST`.
/// </summary>
public sealed class BusinessRuleException : AppException
{
    public BusinessRuleException(string code, params object?[] args)
        : base(code, args)
    {
    }
}
