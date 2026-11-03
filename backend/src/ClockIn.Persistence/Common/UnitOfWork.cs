using ClockIn.Application.Common.Interfaces;

namespace ClockIn.Persistence.Common;

/// <summary>One transaction per command: every aggregate it saves is committed together, or none is.</summary>
public sealed class UnitOfWork(AppDataConnection db) : IUnitOfWork
{
    private bool _committed;

    public async Task BeginAsync(CancellationToken ct) => await db.BeginTransactionAsync(ct);

    public async Task CommitAsync(CancellationToken ct)
    {
        await db.CommitTransactionAsync(ct);
        _committed = true;
    }

    public async ValueTask DisposeAsync()
    {
        if (!_committed && db.Transaction is not null)
        {
            await db.RollbackTransactionAsync();
        }
    }
}
