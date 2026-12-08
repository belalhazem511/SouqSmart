using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Exceptions;

public class ConflictException(params object?[] args)
    : AppException(ErrorCodes.Conflict, args);
