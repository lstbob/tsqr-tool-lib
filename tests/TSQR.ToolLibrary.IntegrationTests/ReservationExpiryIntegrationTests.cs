using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using TSQR.Common.DomainKernel;
using TSQR.ToolLibrary.Domain;
using TSQR.ToolLibrary.Application.Reservation.Expiry;
using TSQR.ToolLibrary.Application.Security;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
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

    [Fact]
    public async Task Reminder_queries_return_only_open_unreminded_rows_inside_the_window_across_communities()
    {
        var (_, item1, _) = await CreateAvailableItemAsync(communityId: 1);
        var (_, item2, _) = await CreateAvailableItemAsync(communityId: 2);
        var now = Truncated(DateTime.UtcNow);
        var until = now.AddDays(1);
        var pending = await InsertReservationAsync(item1, Pending, 1, now.AddHours(5), 1);
        var confirmed = await InsertReservationAsync(item2, Confirmed, 1, until, 2);
        var atNow = await InsertReservationAsync(item1, Pending, 2, now, 1);
        var beyond = await InsertReservationAsync(item2, Pending, 2, until.AddSeconds(1), 2);
        var active = await InsertReservationAsync(item1, Active, 3, now.AddHours(5), 1);
        var cancelled = await InsertReservationAsync(item2, Cancelled, 3, now.AddHours(5), 2);
        var reminded = await InsertReservationAsync(item1, Pending, 4, now.AddHours(5), 1);
        await Database.ExecuteAsync(
            "UPDATE Reservations SET PickupReminderSentAt = @at WHERE Id = @id", ("at", now), ("id", reminded));

        var loanItem1 = await InsertLoanAsync(item1, 1, 1, now.AddHours(5));
        var loanItem2 = await InsertLoanAsync(item2, 1, 2, until);
        var loanAtNow = await InsertLoanAsync(item1, 1, 1, now);
        var loanBeyond = await InsertLoanAsync(item2, 1, 2, until.AddSeconds(1));
        var loanReturned = await InsertLoanAsync(item1, 2, 1, now.AddHours(5));
        var loanReminded = await InsertLoanAsync(item2, 1, 2, now.AddHours(5));
        await Database.ExecuteAsync(
            "UPDATE Loans SET ReturnReminderSentAt = @at WHERE Id = @id", ("at", now), ("id", loanReminded));

        var queries = new DueReminderQueries(Connections);
        var pickups = (await queries.GetPickupRemindersDueAsync(now, until, 100_000, CancellationToken.None))
            .ToDictionary(d => d.ReservationId.Value, d => d.CommunityId.Value);
        var returns = (await queries.GetReturnRemindersDueAsync(now, until, 100_000, CancellationToken.None))
            .ToDictionary(d => d.LoanId.Value, d => d.CommunityId.Value);

        Assert.Equal(1, pickups[pending]);
        Assert.Equal(2, pickups[confirmed]);
        foreach (var excluded in new[] { atNow, beyond, active, cancelled, reminded })
            Assert.DoesNotContain(excluded, pickups.Keys);
        Assert.Equal(1, returns[loanItem1]);
        Assert.Equal(2, returns[loanItem2]);
        foreach (var excluded in new[] { loanAtNow, loanBeyond, loanReturned, loanReminded })
            Assert.DoesNotContain(excluded, returns.Keys);
    }

    [Fact]
    public async Task Process_manager_records_the_reminder_times_and_a_second_run_changes_nothing()
    {
        var (_, item1, _) = await CreateAvailableItemAsync(communityId: 1);
        var (_, item2, _) = await CreateAvailableItemAsync(communityId: 2);
        var now = Truncated(DateTime.UtcNow);
        var reservation = await InsertReservationAsync(item1, Pending, 1, now.AddHours(5), 1);
        var loan = await InsertLoanAsync(item2, 1, 2, now.AddHours(6));

        await NewProcessManager(now).RunOnceAsync(CancellationToken.None);

        Assert.Equal(now, await Database.ScalarAsync<DateTime>(
            "SELECT PickupReminderSentAt FROM Reservations WHERE Id = @id", ("id", reservation)));
        Assert.Equal(now, await Database.ScalarAsync<DateTime>(
            "SELECT ReturnReminderSentAt FROM Loans WHERE Id = @id", ("id", loan)));
        var before = await ReminderVersionsAsync(reservation, loan);

        await NewProcessManager(now.AddHours(1)).RunOnceAsync(CancellationToken.None);

        Assert.Equal(before, await ReminderVersionsAsync(reservation, loan));
        Assert.Equal(now, await Database.ScalarAsync<DateTime>(
            "SELECT PickupReminderSentAt FROM Reservations WHERE Id = @id", ("id", reservation)));
    }

    [Fact]
    public async Task Reminder_sent_times_survive_loading_through_the_repositories_and_saving_again()
    {
        var (_, item1, _) = await CreateAvailableItemAsync(communityId: 1);
        var (_, item2, _) = await CreateAvailableItemAsync(communityId: 1);
        var now = Truncated(DateTime.UtcNow);
        var reservation = await InsertReservationAsync(item1, Pending, 1, now.AddHours(5), 1);
        var loan = await InsertLoanAsync(item2, 1, 1, now.AddHours(6));
        await NewProcessManager(now).RunOnceAsync(CancellationToken.None);

        using (var scope = Factory.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<BackgroundCommunityScope>().Enter(CommunityId.Create(1).Value);
            var reservations = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var loans = scope.ServiceProvider.GetRequiredService<ILoanRepository>();
            var loadedReservation = Assert.Single(await reservations.GetByItemIdAsync(new(item1)));
            var loadedLoan = await loans.GetActiveLoanByItemAsync(new(item2));
            Assert.NotNull(loadedLoan);
            Assert.Equal(now, loadedReservation.PickupReminderSentAt);
            Assert.Equal(now, loadedLoan.ReturnReminderSentAt);

            reservations.Update(loadedReservation);
            loans.Update(loadedLoan);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        Assert.Equal(now, await Database.ScalarAsync<DateTime>(
            "SELECT PickupReminderSentAt FROM Reservations WHERE Id = @id", ("id", reservation)));
        Assert.Equal(now, await Database.ScalarAsync<DateTime>(
            "SELECT ReturnReminderSentAt FROM Loans WHERE Id = @id", ("id", loan)));
    }

    private static DateTime Truncated(DateTime value) =>
        new(value.Ticks - value.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);

    private async Task<string> ReminderVersionsAsync(int reservation, int loan) =>
        string.Join(
            "|",
            await Database.ScalarAsync<string>("SELECT xmin::text FROM Reservations WHERE Id = @id", ("id", reservation)),
            await Database.ScalarAsync<string>("SELECT xmin::text FROM Loans WHERE Id = @id", ("id", loan)));

    private async Task<int> InsertLoanAsync(int itemId, int status, int communityId, DateTime due)
    {
        var memberId = await CreateMemberAsync(communityId: communityId);
        return await Database.ScalarAsync<int>(
            @"INSERT INTO Loans (MemberId, CheckoutDate, DueDate, ItemId, Status, CommunityId)
              VALUES (@memberId, @checkout, @due, @itemId, @status, @communityId) RETURNING Id",
            ("memberId", memberId),
            ("checkout", due.AddDays(-7)),
            ("due", due),
            ("itemId", itemId),
            ("status", status),
            ("communityId", communityId));
    }

    private ReservationExpiryProcessManager NewProcessManager(DateTime now) =>
        new(
            Factory.Services.GetRequiredService<IServiceScopeFactory>(),
            new FakeTimeProvider(new DateTimeOffset(DateTime.SpecifyKind(now, DateTimeKind.Utc))),
            new PostgresAdvisoryLock(Connections),
            new ExpiredReservationQueries(Connections),
            new DueReminderQueries(Connections),
            new ReminderSchedule(TimeSpan.FromDays(1)),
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
