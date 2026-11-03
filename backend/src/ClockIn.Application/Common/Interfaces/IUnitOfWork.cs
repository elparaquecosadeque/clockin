namespace ClockIn.Application.Common.Interfaces;

/// <summary>The transaction of one command. Disposing without committing rolls back.</summary>
public interface IUnitOfWork : IAsyncDisposable
{
    Task BeginAsync(CancellationToken ct);

    Task CommitAsync(CancellationToken ct);
}
