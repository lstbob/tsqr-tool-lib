using TSQR.Common.Messaging;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Inbox;

public sealed class SqlInboxUnitOfWork(ISqlUnitOfWork uow) : IInboxUnitOfWork
{
    public Task BeginAsync(CancellationToken cancellationToken = default)
    {
        _ = uow.Connection;
        return Task.CompletedTask;
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default) =>
        await uow.SaveChangesAsync(cancellationToken);

    public Task RollbackAsync(CancellationToken cancellationToken = default) =>
        uow.RollbackAsync(cancellationToken);
}
