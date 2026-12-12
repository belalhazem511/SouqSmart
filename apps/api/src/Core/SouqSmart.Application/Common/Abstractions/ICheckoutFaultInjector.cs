namespace SouqSmart.Application.Common.Abstractions;

/// <summary>
/// Test seam for S7 fault injection. Production registers a no-op implementation.
/// </summary>
public interface ICheckoutFaultInjector
{
    void ThrowIfRequested(string stage);
}

public sealed class NullCheckoutFaultInjector : ICheckoutFaultInjector
{
    public void ThrowIfRequested(string stage) { }
}