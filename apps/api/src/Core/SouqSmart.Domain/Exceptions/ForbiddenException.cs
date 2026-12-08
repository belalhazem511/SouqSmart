using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Exceptions;

public class ForbiddenException(params object?[] args)
    : AppException(ErrorCodes.Forbidden, args);
