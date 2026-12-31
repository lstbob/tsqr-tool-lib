using System.Data;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper;

public sealed class DapperUnitOfWork(
    IDbConnectionFactory connectionFactory) : ISqlUnitOfWork, IDisposable
{
    private IDbConnection _connection = null!;
    private IDbTransaction? _transaction;
    private DapperConnection? _connectionAdapter;
    private bool _disposed;

    public ISqlConnection Connection
    {
        get
        {
            EnsureConnection();
            return _connectionAdapter!;
        }
    }

    private void EnsureConnection()
    {
        if (_connectionAdapter is not null)
            return;

        _connection = connectionFactory.CreateConnection();
        _connection.Open();
        _transaction = _connection.BeginTransaction();
        _connectionAdapter = new DapperConnection(_connection, _transaction);
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var transaction = _transaction;
        if (transaction is null)
            return Task.FromResult(0);

        _transaction = null;
        var committed = false;
        try
        {
            transaction.Commit();
            committed = true;
            _connectionAdapter = new DapperConnection(_connection, null);
            return Task.FromResult(0);
        }
        finally
        {
            if (!committed)
                try { transaction.Rollback(); } catch { }
            transaction.Dispose();
            if (!committed)
            {
                _connection?.Dispose();
                _connection = null!;
                _connectionAdapter = null;
            }
        }
    }

    public Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        var transaction = _transaction;
        _transaction = null;
        if (transaction is not null)
        {
            try { transaction.Rollback(); } catch { }
            transaction.Dispose();
        }

        _connection?.Dispose();
        _connection = null!;
        _connectionAdapter = null;
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            if (_transaction is not null)
            {
                try { _transaction.Rollback(); } catch { }
                _transaction.Dispose();
            }
            _connection?.Dispose();
            _disposed = true;
        }
    }
}
