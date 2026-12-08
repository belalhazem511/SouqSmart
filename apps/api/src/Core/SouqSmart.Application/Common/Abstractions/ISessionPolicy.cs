namespace SouqSmart.Application.Common.Abstractions;

/// <summary>Session lifetime settings, bound from configuration so the values are not code constants.</summary>
public interface ISessionPolicy
{
    TimeSpan SessionLifetime { get; }

    /// <summary>Sliding window: a session older than this is not extended further.</summary>
    TimeSpan AbsoluteSessionLifetime { get; }
}
