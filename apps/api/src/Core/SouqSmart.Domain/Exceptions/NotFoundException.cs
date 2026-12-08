using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Exceptions;

public class NotFoundException(params object?[] args)
    : AppException(ErrorCodes.NotFound, args);
