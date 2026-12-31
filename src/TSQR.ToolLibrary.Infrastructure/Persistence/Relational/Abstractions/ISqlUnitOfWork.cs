using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

public interface ISqlUnitOfWork : IUnitOfWork
{
    ISqlConnection Connection { get; }

    Task RollbackAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This unit of work cannot roll back explicitly.");
}
