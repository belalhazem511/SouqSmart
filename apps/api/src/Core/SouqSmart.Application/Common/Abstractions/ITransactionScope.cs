using System;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>
/// A transaction started by a store. Application code never touches EF Core directly.
/// </summary>
public interface ITransactionScope : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}