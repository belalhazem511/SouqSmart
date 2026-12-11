namespace SouqSmart.Application.Common.Abstractions;

/// <summary>Single source of "now" so time-dependent rules stay testable.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
