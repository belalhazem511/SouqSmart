using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Exceptions;

public class UnAuthorizedException(params object?[] args)
    : AppException(ErrorCodes.Unauthorized, args);
