using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using TSQR.ToolLibrary.Application.Reservation.Expiry;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Postgres;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class ReservationExpiryIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    private const int Pending = 1;
    private const int Confirmed = 2;
    private const int Active = 3;
    private const int Cancelled = 4;
    private const int Reserved = 2;

    private IDbConnectionFactory Connections => Factory.Services.GetRequiredService<IDbConnectionFactory>();

    [Fact]
    public async Task Advisory_lock_refuses_second_acquirer_until_first_releases()
    {
        var first = new PostgresAdvisoryLock(Connections);
        var second = new PostgresAdvisoryLock(Connections);

        var firstHandle = await first.TryAcquireAsync(CancellationToken.None);
        Assert.NotNull(firstHandle);

        var refused = await second.TryAcquireAsync(CancellationToken.None);
        Assert.Null(refused);

        await firstHandle.DisposeAsync();

        var granted = await second.TryAcquireAsync(CancellationToken.None);
        Assert.NotNull(granted);
        await granted.DisposeAsync();
    }

    [Fact]
    public async Task Due_query_returns_only_due_pending_or_confirmed_reservations_across_communities()
    {
        var (_, item1, _) = await CreateAvailableItemAsync(communityId: 1);
        var (_, item2, _) = await CreateAvailableItemAsync(communityId: 2);
        var now = DateTime.UtcNow;
        var duePending = await InsertReservationAsync(item1, Pending, 1, now.AddDays(-1), 1);
        var dueConfirmed = await InsertReservationAsync(item2, Confirmed, 1, now.AddDays(-2), 2);
        var notDue = await InsertReservationAsync(item1, Pending, 2, now.AddDays(5), 1);
        var active = await InsertReservationAsync(item2, Active, 2, now.AddDays(-3), 2);
        var cancelled = await InsertReservationAsync(item1, Cancelled, 3, now.AddDays(-3), 1);

        var due = await new ExpiredReservationQueries(Connections)
            .GetDueAsync(now, 100_000, CancellationToken.None);

        var byId = due.ToDictionary(d => d.ReservationId.Value, d => d.CommunityId.Value);
        Assert.Equal(1, byId[duePending]);
        Assert.Equal(2, byId[dueConfirmed]);
        Assert.DoesNotContain(notDue, byId.Keys);
        Assert.DoesNotContain(active, byId.Keys);
        Assert.DoesNotContain(cancelled, byId.Keys);
    }

    [Fact]
    public async Task Process_manager_expires_due_reservation_moves_queue_and_second_run_changes_nothing()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        await Database.ExecuteAsync("UPDATE InventoryItems SET Status = @status WHERE Id = @id",
            ("status", Reserved), ("id", itemId));
        var now = DateTime.UtcNow;
        var first = await InsertReservationAsync(itemId, Pending, 1, now.AddDays(-1), 1);
        var second = await InsertReservationAsync(itemId, Pending, 2, now.AddDays(7), 1);

        for (var attempt = 0; attempt < 10; attempt++)
        {
            await NewProcessManager(now).RunOnceAsync(CancellationToken.None);
            if (await StatusOf(first) == Cancelled)
                break;
            await Task.Delay(300);
        }

        Assert.Equal(Cancelled, await StatusOf(first));
        Assert.Equal(1, await Database.ScalarAsync<int>(
            "SELECT QueuePosition FROM Reservations WHERE Id = @id", ("id", second)));
        Assert.Equal(Pending, await StatusOf(second));
        Assert.Equal(Reserved, await Database.ScalarAsync<int>(
            "SELECT Status FROM InventoryItems WHERE Id = @id", ("id", itemId)));

        var before = await RowVersionsAsync(first, second, itemId);

        await NewProcessManager(now).RunOnceAsync(CancellationToken.None);

        Assert.Equal(before, await RowVersionsAsync(first, second, itemId));
    }

    private ReservationExpiryProcessManager NewProcessManager(DateTime now) =>
        new(
            Factory.Services.GetRequiredService<IServiceScopeFactory>(),
            new FakeTimeProvider(new DateTimeOffset(DateTime.SpecifyKind(now, DateTimeKind.Utc))),
            new PostgresAdvisoryLock(Connections),
            new ExpiredReservationQueries(Connections),
            NullLogger<ReservationExpiryProcessManager>.Instance);

    private async Task<int> StatusOf(int reservationId) =>
        await Database.ScalarAsync<int>("SELECT Status FROM Reservations WHERE Id = @id", ("id", reservationId));

    private async Task<string> RowVersionsAsync(int first, int second, int itemId) =>
        string.Join(
            "|",
            await Database.ScalarAsync<string>("SELECT xmin::text FROM Reservations WHERE Id = @id", ("id", first)),
            await Database.ScalarAsync<string>("SELECT xmin::text FROM Reservations WHERE Id = @id", ("id", second)),
            await Database.ScalarAsync<string>("SELECT xmin::text FROM InventoryItems WHERE Id = @id", ("id", itemId)));

    private async Task<int> InsertReservationAsync(
        int itemId, int status, int position, DateTime expiry, int communityId) =>
        await Database.ScalarAsync<int>(
            @"INSERT INTO Reservations (ItemId, MemberId, ReservationDate, ExpiryDate, Status, IsConfirmed, QueuePosition, CommunityId)
              VALUES (@itemId, 1, @reserved, @expiry, @status, @confirmed, @position, @communityId) RETURNING Id",
            ("itemId", itemId),
            ("reserved", expiry.AddDays(-14)),
            ("expiry", expiry),
            ("status", status),
            ("confirmed", status == Confirmed),
            ("position", position),
            ("communityId", communityId));
}
