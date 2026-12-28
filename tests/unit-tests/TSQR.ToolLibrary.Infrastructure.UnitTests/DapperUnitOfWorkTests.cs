using System.Data;
using System.Diagnostics.CodeAnalysis;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper;

namespace TSQR.ToolLibrary.Infrastructure.UnitTests;

public sealed class DapperUnitOfWorkTests
{
    [Fact]
    public async Task A_temporary_commit_error_reaches_the_caller()
    {
        var error = new IOException("connection reset");
        var factory = new FakeFactory(error);
        using var uow = new DapperUnitOfWork(factory);
        _ = uow.Connection;

        var thrown = await Assert.ThrowsAsync<IOException>(() => uow.SaveChangesAsync());

        Assert.Same(error, thrown);
    }

    [Fact]
    public async Task A_failed_commit_is_attempted_once_only()
    {
        var factory = new FakeFactory(new IOException("connection reset"));
        using var uow = new DapperUnitOfWork(factory);
        _ = uow.Connection;

        await Assert.ThrowsAsync<IOException>(() => uow.SaveChangesAsync());

        Assert.Equal(1, factory.Transactions.Sum(t => t.CommitCount));
        Assert.Single(factory.Connections);
        Assert.Single(factory.Transactions);
    }

    [Fact]
    public async Task A_failed_commit_releases_the_transaction_and_the_connection()
    {
        var factory = new FakeFactory(new IOException("connection reset"));
        using var uow = new DapperUnitOfWork(factory);
        _ = uow.Connection;

        await Assert.ThrowsAsync<IOException>(() => uow.SaveChangesAsync());

        Assert.True(factory.Transactions[0].Disposed);
        Assert.True(factory.Connections[0].Disposed);
    }

    [Fact]
    public async Task Saving_without_an_open_transaction_does_not_throw()
    {
        var factory = new FakeFactory(null);
        using var uow = new DapperUnitOfWork(factory);

        var result = await Record.ExceptionAsync(() => uow.SaveChangesAsync());

        Assert.Null(result);
        Assert.Empty(factory.Connections);
    }

    [Fact]
    public async Task Saving_again_after_a_successful_commit_does_not_throw()
    {
        var factory = new FakeFactory(null);
        using var uow = new DapperUnitOfWork(factory);
        _ = uow.Connection;
        await uow.SaveChangesAsync();

        var result = await Record.ExceptionAsync(() => uow.SaveChangesAsync());

        Assert.Null(result);
        Assert.Equal(1, factory.Transactions.Sum(t => t.CommitCount));
    }

    [Fact]
    public async Task A_successful_commit_commits_once()
    {
        var factory = new FakeFactory(null);
        using var uow = new DapperUnitOfWork(factory);
        _ = uow.Connection;

        await uow.SaveChangesAsync();

        Assert.Equal(1, factory.Transactions[0].CommitCount);
        Assert.True(factory.Transactions[0].Disposed);
    }

    private sealed class FakeFactory(Exception? commitError) : IDbConnectionFactory
    {
        public List<FakeConnection> Connections { get; } = [];
        public List<FakeTransaction> Transactions { get; } = [];

        public IDbConnection CreateConnection()
        {
            var connection = new FakeConnection(this, commitError);
            Connections.Add(connection);
            return connection;
        }
    }

    private sealed class FakeConnection(FakeFactory factory, Exception? commitError) : IDbConnection
    {
        public bool Disposed { get; private set; }
        [AllowNull]
        public string ConnectionString { get; set; } = "";
        public int ConnectionTimeout => 0;
        public string Database => "fake";
        public ConnectionState State { get; private set; } = ConnectionState.Closed;

        public IDbTransaction BeginTransaction()
        {
            var transaction = new FakeTransaction(this, commitError);
            factory.Transactions.Add(transaction);
            return transaction;
        }

        public IDbTransaction BeginTransaction(IsolationLevel il) => BeginTransaction();
        public void ChangeDatabase(string databaseName) { }
        public void Close() => State = ConnectionState.Closed;
        public IDbCommand CreateCommand() => throw new NotSupportedException();
        public void Open() => State = ConnectionState.Open;

        public void Dispose()
        {
            Disposed = true;
            State = ConnectionState.Closed;
        }
    }

    private sealed class FakeTransaction(IDbConnection connection, Exception? commitError) : IDbTransaction
    {
        public int CommitCount { get; private set; }
        public int RollbackCount { get; private set; }
        public bool Disposed { get; private set; }
        public IDbConnection? Connection => connection;
        public IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;

        public void Commit()
        {
            CommitCount++;
            if (commitError is not null)
                throw commitError;
        }

        public void Rollback() => RollbackCount++;
        public void Dispose() => Disposed = true;
    }
}
