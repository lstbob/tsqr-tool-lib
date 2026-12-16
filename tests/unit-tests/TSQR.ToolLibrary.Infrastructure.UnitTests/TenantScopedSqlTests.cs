using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MaintenanceAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Mappings;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Postgres;

namespace TSQR.ToolLibrary.Infrastructure.UnitTests;

public sealed class TenantScopedSqlTests
{
    private const string TenantPredicate = "CommunityId = @CommunityId";

    private static readonly ISqlEntityMapping[] TenantMappings =
    [
        new InventoryItemMapping(),
        new LoanMapping(),
        new MaintenanceRecordMapping(),
        new MemberMapping(),
        new ReservationMapping(),
        new ToolMapping(),
    ];

    [Fact]
    public Task MemberMapping_GetByIdAsync_filters_by_community() =>
        AssertScopedLookup((db, community) => new MemberMapping().GetByIdAsync(db, new MemberId(1), community));

    [Fact]
    public Task ToolMapping_GetByIdAsync_filters_by_community() =>
        AssertScopedLookup((db, community) => new ToolMapping().GetByIdAsync(db, new ToolId(1), community));

    [Fact]
    public Task InventoryItemMapping_GetByIdAsync_filters_by_community() =>
        AssertScopedLookup((db, community) => new InventoryItemMapping().GetByIdAsync(db, new InventoryItemId(1), community));

    [Fact]
    public Task ReservationMapping_GetByIdAsync_filters_by_community() =>
        AssertScopedLookup((db, community) => new ReservationMapping().GetByIdAsync(db, new ReservationId(1), community));

    [Fact]
    public Task LoanMapping_GetByIdAsync_filters_by_community() =>
        AssertScopedLookup((db, community) => new LoanMapping().GetByIdAsync(db, new LoanId(1), community));

    [Fact]
    public Task MaintenanceRecordMapping_GetByIdAsync_filters_by_community() =>
        AssertScopedLookup((db, community) => new MaintenanceRecordMapping().GetByIdAsync(db, new MaintenanceRecordId(1), community));

    [Fact]
    public void An_update_does_not_change_the_community_of_a_row()
    {
        foreach (var mapping in TenantMappings)
        {
            var sql = mapping.UpdateSql;
            var setIndex = sql.IndexOf("SET", StringComparison.Ordinal);
            var whereIndex = sql.IndexOf("WHERE", StringComparison.Ordinal);
            Assert.True(setIndex >= 0 && whereIndex > setIndex, $"{mapping.TableName} update needs SET before WHERE.");

            var setClause = sql[setIndex..whereIndex];
            var whereClause = sql[whereIndex..];

            Assert.DoesNotContain("CommunityId", setClause);
            Assert.Contains(TenantPredicate, whereClause);
        }
    }

    [Fact]
    public void A_delete_matches_only_rows_of_the_community()
    {
        foreach (var mapping in TenantMappings)
        {
            Assert.True(
                mapping.DeleteSql.Contains(TenantPredicate, StringComparison.Ordinal),
                $"{mapping.TableName} delete must filter by CommunityId.");
        }
    }

    [Fact]
    public void A_stored_loan_update_and_delete_parameters_carry_the_community_of_the_loan()
    {
        var mapping = new LoanMapping();
        var loan = Loan.Rehydrate(
            new LoanId(10),
            new MemberId(7),
            DateTime.UtcNow.AddDays(-2),
            DateTime.UtcNow.AddDays(5),
            new InventoryItemId(3),
            LoanStatus.Active,
            returnedDate: null,
            fineAccrued: 0m,
            lateFeePerDay: 1m,
            renewalCount: 0,
            communityId: 1);

        Assert.Equal(1, RecordingSqlConnection.Parameter(mapping.ToUpdateParameters(loan), "CommunityId"));
        Assert.Equal(1, RecordingSqlConnection.Parameter(mapping.ToDeleteParameters(loan), "CommunityId"));
    }

    [Fact]
    public void A_maintenance_record_insert_carries_the_community_of_the_record()
    {
        var mapping = new MaintenanceRecordMapping();
        var record = NewRecord(communityId: 2);

        Assert.Contains("CommunityId", mapping.InsertSql);
        Assert.Contains("@CommunityId", mapping.InsertSql);
        Assert.Equal(2, RecordingSqlConnection.Parameter(mapping.ToInsertParameters(record), "CommunityId"));
        Assert.Equal(2, RecordingSqlConnection.Parameter(mapping.ToUpdateParameters(record), "CommunityId"));
        Assert.Equal(2, RecordingSqlConnection.Parameter(mapping.ToDeleteParameters(record), "CommunityId"));
    }

    [Fact]
    public async Task A_maintenance_record_keeps_the_community_of_its_inventory_item_when_read_again()
    {
        var connection = new RecordingSqlConnection
        {
            Row = type => Build(
                type,
                ("Id", new MaintenanceRecordId(5)),
                ("ItemId", new InventoryItemId(3)),
                ("ReportedById", new MemberId(7)),
                ("ReportedDate", DateTime.UtcNow),
                ("Description", "Blade is bent"),
                ("Status", MaintenanceStatus.Reported),
                ("RowVersion", 9L),
                ("CommunityId", 2)),
        };

        var record = await new MaintenanceRecordMapping().GetByIdAsync(connection, new MaintenanceRecordId(5), 2);

        Assert.NotNull(record);
        Assert.Equal(2, record.CommunityId);
        Assert.Contains("CommunityId", connection.Calls[0].Sql);
    }

    [Fact]
    public async Task SqlRepository_GetByIdAsync_sends_the_community_of_the_caller()
    {
        var connection = new RecordingSqlConnection();
        var repository = new SqlRepository<Member, MemberId>(
            uow: new StubSqlUnitOfWork(connection),
            mapping: new MemberMapping(),
            dialect: new PostgresDialect(),
            eventCollector: new StubEventCollector(),
            currentCommunity: new FakeCurrentCommunity(2));

        var member = await repository.GetByIdAsync(new MemberId(1));

        Assert.Null(member);
        var call = Assert.Single(connection.Calls);
        Assert.Contains(TenantPredicate, call.Sql);
        Assert.Equal(2, RecordingSqlConnection.Parameter(call.Parameters, "CommunityId"));
    }

    [Fact]
    public async Task MemberAccountRepository_GetBySubjectAsync_filters_by_the_community_of_the_caller()
    {
        var connection = new RecordingSqlConnection();
        var repository = new MemberAccountRepository(
            uow: new StubSqlUnitOfWork(connection),
            currentCommunity: new FakeCurrentCommunity(2));

        await repository.GetBySubjectAsync(Guid.NewGuid());

        var call = Assert.Single(connection.Calls);
        Assert.Contains("JOIN Members", call.Sql);
        Assert.Contains(TenantPredicate, call.Sql);
        Assert.Equal(2, RecordingSqlConnection.Parameter(call.Parameters, "CommunityId"));
    }

    [Fact]
    public async Task A_user_is_resolved_only_to_a_member_of_the_callers_community()
    {
        const int linkedMemberCommunity = 1;
        var connection = new RecordingSqlConnection
        {
            Scalar = (sql, parameters) =>
                sql.Contains(TenantPredicate, StringComparison.Ordinal)
                && Equals(RecordingSqlConnection.Parameter(parameters, "CommunityId"), linkedMemberCommunity)
                    ? 5
                    : null,
        };
        var repository = new MemberAccountRepository(
            uow: new StubSqlUnitOfWork(connection),
            currentCommunity: new FakeCurrentCommunity(2));

        var memberId = await repository.GetBySubjectAsync(Guid.NewGuid());

        Assert.Null(memberId);
    }

    [Fact]
    public async Task MemberAccountRepository_GetCommunityIdBySubjectAsync_is_not_filtered_by_the_caller()
    {
        var connection = new RecordingSqlConnection { Scalar = (_, _) => 1 };
        var repository = new MemberAccountRepository(
            uow: new StubSqlUnitOfWork(connection),
            currentCommunity: new FakeCurrentCommunity(2));

        var community = await repository.GetCommunityIdBySubjectAsync(Guid.NewGuid());

        Assert.Equal(1, community);
        var call = Assert.Single(connection.Calls);
        Assert.DoesNotContain("@CommunityId", call.Sql);
    }

    [Fact]
    public async Task DapperLoanRepository_queries_send_the_community_of_the_caller()
    {
        var connection = new RecordingSqlConnection();
        var repository = new DapperLoanRepository(
            uow: new StubSqlUnitOfWork(connection),
            mapping: new LoanMapping(),
            dialect: new PostgresDialect(),
            eventCollector: new StubEventCollector(),
            currentCommunity: new FakeCurrentCommunity(2));

        await repository.GetActiveLoansByMemberAsync(new MemberId(1));
        await repository.GetActiveLoanByItemAsync(new InventoryItemId(1));

        AssertEveryCallIsScoped(connection, expectedCalls: 2);
    }

    [Fact]
    public async Task DapperFineAccountRepository_queries_send_the_community_of_the_caller()
    {
        var connection = new RecordingSqlConnection
        {
            Row = type => type.Name == "FineAccountRow"
                ? Build(type, ("Id", 3), ("MemberId", 1), ("CommunityId", 2), ("Currency", "EUR"), ("RowVersion", 1L))
                : null,
        };
        var repository = new DapperFineAccountRepository(
            uow: new StubSqlUnitOfWork(connection),
            mapping: new FineAccountMapping(),
            dialect: new PostgresDialect(),
            eventCollector: new StubEventCollector(),
            currentCommunity: new FakeCurrentCommunity(2));

        await repository.GetByMemberAsync(new MemberId(1));

        AssertEveryCallIsScoped(connection, expectedCalls: 2);
    }

    [Fact]
    public async Task DapperReservationRepository_queries_send_the_community_of_the_caller()
    {
        var connection = new RecordingSqlConnection();
        var repository = new DapperReservationRepository(
            uow: new StubSqlUnitOfWork(connection),
            mapping: new ReservationMapping(),
            dialect: new PostgresDialect(),
            eventCollector: new StubEventCollector(),
            currentCommunity: new FakeCurrentCommunity(2));

        await repository.GetByItemIdAsync(new InventoryItemId(1));

        AssertEveryCallIsScoped(connection, expectedCalls: 1);
    }

    [Fact]
    public async Task ToolQueries_send_the_community_of_the_caller()
    {
        var connection = new RecordingSqlConnection();
        var queries = new ToolQueries(
            uow: new StubSqlUnitOfWork(connection),
            currentCommunity: new FakeCurrentCommunity(2));

        await queries.GetAllAsync();
        await queries.GetStatsAsync();

        AssertEveryCallIsScoped(connection, expectedCalls: 3);
    }

    [Fact]
    public async Task ManufacturerLookup_sends_the_community_of_the_caller()
    {
        var connection = new RecordingSqlConnection();
        var lookup = new ManufacturerLookup(
            uow: new StubSqlUnitOfWork(connection),
            currentCommunity: new FakeCurrentCommunity(2));

        await lookup.GetAllAsync();
        await lookup.GetByIdAsync(new ManufacturerId(1));

        AssertEveryCallIsScoped(connection, expectedCalls: 2);
    }

    [Fact]
    public async Task DashboardQueries_count_only_the_community_of_the_caller()
    {
        var connection = new RecordingSqlConnection();
        var queries = new DashboardQueries(
            uow: new StubSqlUnitOfWork(connection),
            currentCommunity: new FakeCurrentCommunity(2));

        await queries.GetStatsAsync();

        AssertEveryCallIsScoped(connection, expectedCalls: 5);
    }

    private static async Task AssertScopedLookup(Func<ISqlConnection, int, Task> lookup)
    {
        var connection = new RecordingSqlConnection();

        await lookup(connection, 2);

        var call = connection.Calls.First();
        Assert.Contains(TenantPredicate, call.Sql);
        Assert.Equal(2, RecordingSqlConnection.Parameter(call.Parameters, "CommunityId"));
    }

    private static void AssertEveryCallIsScoped(RecordingSqlConnection connection, int expectedCalls)
    {
        Assert.Equal(expectedCalls, connection.Calls.Count);
        foreach (var (sql, parameters) in connection.Calls)
        {
            Assert.Contains(TenantPredicate, sql);
            Assert.Equal(2, RecordingSqlConnection.Parameter(parameters, "CommunityId"));
        }
    }

    private static MaintenanceRecord NewRecord(int communityId)
    {
        var result = MaintenanceRecord.Create(
            new InventoryItemId(3),
            new MemberId(7),
            "Blade is bent",
            communityId);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static object Build(Type type, params (string Name, object? Value)[] values)
    {
        var instance = Activator.CreateInstance(type, nonPublic: true)!;
        foreach (var (name, value) in values)
            type.GetProperty(name)?.SetValue(instance, value);

        return instance;
    }
}
