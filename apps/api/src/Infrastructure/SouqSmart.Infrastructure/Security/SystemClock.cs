using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Infrastructure.Security;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
