using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Exceptions;

public class BadRequestException(params object?[] args)
    : AppException(ErrorCodes.BadRequest, args);
