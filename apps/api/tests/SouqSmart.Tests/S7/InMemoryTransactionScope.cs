using SouqSmart.Application.Common.Abstractions;

namespace SouqSmart.Tests.S7;

public sealed class InMemoryTransactionScope : ITransactionScope
{
    public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}