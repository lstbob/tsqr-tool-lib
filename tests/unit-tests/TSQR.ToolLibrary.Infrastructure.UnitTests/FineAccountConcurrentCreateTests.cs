using Npgsql;
using TSQR.ToolLibrary.Domain;
using TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Mappings;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Postgres;

namespace TSQR.ToolLibrary.Infrastructure.UnitTests;

public sealed class FineAccountConcurrentCreateTests
{
    [Fact]
    public async Task AddAsync_unique_violation_on_the_fine_account_insert_is_a_concurrency_conflict()
    {
        var connection = new RecordingSqlConnection
        {
            Scalar = (_, _) => throw Violation(PostgresErrorCodes.UniqueViolation),
        };
        var repository = NewRepository(connection);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repository.AddAsync(NewAccount()));
    }

    [Fact]
    public async Task AddAsync_other_database_errors_are_not_mapped_to_a_concurrency_conflict()
    {
        var connection = new RecordingSqlConnection
        {
            Scalar = (_, _) => throw Violation(PostgresErrorCodes.ForeignKeyViolation),
        };
        var repository = NewRepository(connection);

        await Assert.ThrowsAsync<PostgresException>(() => repository.AddAsync(NewAccount()));
    }

    private static PostgresException Violation(string sqlState) =>
        new("violation", "ERROR", "ERROR", sqlState);

    private static FineAccount NewAccount() =>
        FineAccount.Create(new MemberId(1), 2, Money.DefaultCurrency).Value;

    private static DapperFineAccountRepository NewRepository(RecordingSqlConnection connection) =>
        new(
            uow: new StubSqlUnitOfWork(connection),
            mapping: new FineAccountMapping(),
            dialect: new PostgresDialect(),
            eventCollector: new StubEventCollector(),
            currentCommunity: new FakeCurrentCommunity(2));
}
