using TSQR.Common.Messaging;
using TSQR.ToolLibrary.Application.IntegrationEvents.Inbound;
using TSQR.ToolLibrary.Application.Member.Names;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Inbox;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Postgres;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class InboxIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    private const string Consumer = "tsqr-tool-lib";

    [Fact]
    public async Task A_second_TryBegin_for_the_same_event_returns_false()
    {
        var eventId = Guid.NewGuid();

        Assert.True(await Deliver(eventId, commit: true));
        Assert.False(await Deliver(eventId, commit: true));
        Assert.Equal(1, await Database.ScalarAsync<long>(
            "SELECT count(*) FROM processed_integration_events WHERE event_id = @id AND consumer = @consumer",
            ("id", eventId), ("consumer", Consumer)));
    }

    [Fact]
    public async Task A_rollback_removes_the_inbox_row()
    {
        var eventId = Guid.NewGuid();

        Assert.True(await Deliver(eventId, commit: false));

        Assert.Equal(0, await Database.ScalarAsync<long>(
            "SELECT count(*) FROM processed_integration_events WHERE event_id = @id", ("id", eventId)));
        Assert.True(await Deliver(eventId, commit: true));
    }

    [Fact]
    public async Task A_repeated_event_changes_nothing()
    {
        var user = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        await Process(eventId, new UserNameChanged(user, "Ada King", 2));
        await Database.ExecuteAsync(
            "UPDATE UserNames SET FullName = 'Ada Byron', NameVersion = 3 WHERE UserId = @id", ("id", user));

        await Process(eventId, new UserNameChanged(user, "Ada King", 2));

        Assert.Equal("Ada Byron", await Database.ScalarAsync<string>("SELECT FullName FROM UserNames WHERE UserId = @id", ("id", user)));
        Assert.Equal(3, await Database.ScalarAsync<int>("SELECT NameVersion FROM UserNames WHERE UserId = @id", ("id", user)));
    }

    private async Task<bool> Deliver(Guid eventId, bool commit)
    {
        using var uow = new DapperUnitOfWork(new PostgresConnectionFactory(UserNameStoreIntegrationTests.ConnectionString));
        IInboxUnitOfWork inboxUnit = new SqlInboxUnitOfWork(uow);
        await inboxUnit.BeginAsync();
        var first = await new DapperInboxStore(uow).TryBeginAsync(eventId, Consumer);
        if (commit)
            await inboxUnit.CommitAsync();
        else
            await inboxUnit.RollbackAsync();
        return first;
    }

    private async Task Process(Guid eventId, UserNameChanged message)
    {
        using var uow = new DapperUnitOfWork(new PostgresConnectionFactory(UserNameStoreIntegrationTests.ConnectionString));
        IInboxUnitOfWork inboxUnit = new SqlInboxUnitOfWork(uow);
        await inboxUnit.BeginAsync();
        if (await new DapperInboxStore(uow).TryBeginAsync(eventId, Consumer))
            await new UserNameChangedHandler(new DapperUserNameStore(uow)).HandleAsync(message, CancellationToken.None);
        await inboxUnit.CommitAsync();
    }
}
