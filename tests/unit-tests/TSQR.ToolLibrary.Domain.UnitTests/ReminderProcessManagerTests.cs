using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using TSQR.Common.DomainKernel;
using TSQR.Common.Events;
using TSQR.Common.Interactors;
using TSQR.Common.Results;
using TSQR.Common.WebApi.Tenancy;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Application.Events;
using TSQR.ToolLibrary.Application.Loan.Commands;
using TSQR.ToolLibrary.Application.Reservation.Commands;
using TSQR.ToolLibrary.Application.Reservation.Expiry;
using TSQR.ToolLibrary.Application.Security;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Events;
using TSQR.ToolLibrary.WebApi.Security;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class ReminderProcessManagerTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task The_process_sends_the_due_reminders_in_each_community()
    {
        var r1 = Res(1, 1, ReservationStatus.Pending, "2026-12-21T09:00:00Z");
        var r2 = Res(2, 2, ReservationStatus.Confirmed, "2026-12-20T18:00:00Z");
        var r3 = Res(3, 1, ReservationStatus.Pending, "2026-12-22T09:00:00Z");
        var r4 = Res(4, 1, ReservationStatus.Active, "2026-12-21T09:00:00Z");
        var l1 = Ln(1, 1, LoanStatus.Active, "2026-12-21T08:00:00Z");
        var l2 = Ln(2, 2, LoanStatus.Active, "2026-12-20T12:00:00Z");
        var l3 = Ln(3, 1, LoanStatus.Active, "2026-12-25T08:00:00Z");
        var l4 = Ln(4, 1, LoanStatus.Returned, "2026-12-21T08:00:00Z");
        var world = new World([r1, r2, r3, r4], [l1, l2, l3, l4]);

        await world.RunAsync();

        Assert.Equal(
            [r1.Id.Value, r2.Id.Value],
            world.Store.Events.OfType<PickupDueReminderEvent>().Select(e => e.ReservationId.Value).Order());
        Assert.Equal(
            [l1.Id.Value, l2.Id.Value],
            world.Store.Events.OfType<ReturnReminderEvent>().Select(e => e.LoanId.Value).Order());
        Assert.Equal(Now, r1.PickupReminderSentAt);
        Assert.Equal(Now, r2.PickupReminderSentAt);
        Assert.Null(r3.PickupReminderSentAt);
        Assert.Null(r4.PickupReminderSentAt);
        Assert.Equal(Now, l1.ReturnReminderSentAt);
        Assert.Equal(Now, l2.ReturnReminderSentAt);
        Assert.Null(l3.ReturnReminderSentAt);
        Assert.Null(l4.ReturnReminderSentAt);

        Assert.Equal(4, world.Store.Saves.Count);
        Assert.Equal(4, world.Store.Saves.Select(s => s.Scope).Distinct().Count());
        Assert.Equal(4, world.Store.UnitsOfWork.Distinct().Count());
        Assert.Contains(world.Store.Saves, s => s.Kind == "R" && s.Id == 1 && s.Community == 1);
        Assert.Contains(world.Store.Saves, s => s.Kind == "R" && s.Id == 2 && s.Community == 2);
        Assert.Contains(world.Store.Saves, s => s.Kind == "L" && s.Id == 1 && s.Community == 1);
        Assert.Contains(world.Store.Saves, s => s.Kind == "L" && s.Id == 2 && s.Community == 2);
        Assert.Contains(("R", 2, 2), world.Store.Loads);
        Assert.Contains(("L", 2, 2), world.Store.Loads);
    }

    [Fact]
    public async Task The_events_carry_the_reservation_loan_item_member_and_date()
    {
        var r1 = Res(1, 1, ReservationStatus.Pending, "2026-12-21T09:00:00Z");
        var l1 = Ln(1, 1, LoanStatus.Active, "2026-12-21T08:00:00Z");
        var world = new World([r1], [l1]);

        await world.RunAsync();

        var pickup = Assert.Single(world.Store.Events.OfType<PickupDueReminderEvent>());
        Assert.Equal(r1.Id, pickup.ReservationId);
        Assert.Equal(r1.ItemId, pickup.ItemId);
        Assert.Equal(r1.MemberId, pickup.MemberId);
        Assert.Equal(r1.ExpiryDate, pickup.ExpiryDate);
        var ret = Assert.Single(world.Store.Events.OfType<ReturnReminderEvent>());
        Assert.Equal(l1.Id, ret.LoanId);
        Assert.Equal(l1.ItemId, ret.ItemId);
        Assert.Equal(l1.MemberId, ret.BorrowerId);
        Assert.Equal(l1.DueDate, ret.DueDate);
    }

    [Fact]
    public async Task A_later_run_raises_no_reminder_again()
    {
        var r1 = Res(1, 1, ReservationStatus.Pending, "2026-12-21T09:00:00Z");
        var l1 = Ln(1, 1, LoanStatus.Active, "2026-12-21T08:00:00Z");
        var world = new World([r1], [l1]);
        await world.RunAsync();
        world.Store.Reset();

        await world.RunAsync();
        Assert.Empty(world.Store.Events);
        Assert.Empty(world.Store.Saves);

        world.Time.Advance(TimeSpan.FromHours(1));
        await world.RunAsync();

        Assert.Empty(world.Store.Events);
        Assert.Empty(world.Store.Saves);
        Assert.Empty(world.Store.UnitsOfWork);
        Assert.Equal(Now, r1.PickupReminderSentAt);
        Assert.Equal(Now, l1.ReturnReminderSentAt);
    }

    [Fact]
    public async Task A_failed_reminder_does_not_stop_the_others()
    {
        var r1 = Res(1, 1, ReservationStatus.Pending, "2026-12-21T08:00:00Z");
        var r2 = Res(2, 1, ReservationStatus.Pending, "2026-12-21T09:00:00Z");
        var l1 = Ln(1, 1, LoanStatus.Active, "2026-12-21T08:00:00Z");
        var world = new World([r1, r2], [l1]);
        world.Store.FailSaveForReservation = r1.Id.Value;

        await world.RunAsync();

        Assert.Contains(world.Logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Exception is ConcurrencyConflictException);
        Assert.Contains(world.Store.Events.OfType<PickupDueReminderEvent>(), e => e.ReservationId.Equals(r2.Id));
        Assert.Contains(world.Store.Events.OfType<ReturnReminderEvent>(), e => e.LoanId.Equals(l1.Id));
    }

    [Fact]
    public async Task Another_instance_holding_the_lock_skips_the_reminders()
    {
        var world = new World(
            [Res(1, 1, ReservationStatus.Pending, "2026-12-21T09:00:00Z")],
            [Ln(1, 1, LoanStatus.Active, "2026-12-21T08:00:00Z")]);
        world.Lock.HeldElsewhere = true;

        await world.RunAsync();

        Assert.Equal(0, world.Queries.Calls);
        Assert.Empty(world.Store.Loads);
        Assert.Empty(world.Store.Saves);
        Assert.Empty(world.Store.Events);
    }

    [Fact]
    public async Task A_reservation_past_its_expiry_is_expired_and_gets_no_reminder()
    {
        var expired = Res(1, 1, ReservationStatus.Pending, "2026-12-19T09:00:00Z");
        var soon = Res(2, 1, ReservationStatus.Pending, "2026-12-21T09:00:00Z");
        var world = new World([expired, soon], []);

        await world.RunAsync();

        Assert.Equal(ReservationStatus.Cancelled, expired.Status);
        Assert.Null(expired.PickupReminderSentAt);
        Assert.Equal(Now, soon.PickupReminderSentAt);
        var pickup = Assert.Single(world.Store.Events.OfType<PickupDueReminderEvent>());
        Assert.Equal(soon.Id, pickup.ReservationId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_non_positive_reminder_lead_time_is_rejected(int days)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReminderSchedule(TimeSpan.FromDays(days)));
    }

    [Fact]
    public void A_positive_reminder_lead_time_is_kept()
    {
        Assert.Equal(TimeSpan.FromDays(1), new ReminderSchedule(TimeSpan.FromDays(1)).LeadTime);
    }

    private static DateTime Utc(string value) =>
        DateTime.Parse(value, null, System.Globalization.DateTimeStyles.AdjustToUniversal);

    private static Reservation Res(int id, int community, ReservationStatus status, string expiry) =>
        Reservation.Create(
            new ReservationId(id), new InventoryItemId(id), new MemberId(id + 10), Now.AddDays(-14), Utc(expiry),
            status, status != ReservationStatus.Pending, 1, community);

    private static Loan Ln(int id, int community, LoanStatus status, string due) =>
        Loan.Rehydrate(
            new LoanId(id), new MemberId(id + 20), Utc(due).AddDays(-7), Utc(due), new InventoryItemId(id + 100),
            status, null, 0m, 1m, 0, community);

    private sealed class World
    {
        private readonly ServiceProvider provider;

        public World(Reservation[] reservations, Loan[] loans)
        {
            Time = new FakeTimeProvider(new DateTimeOffset(Now));
            Store = new Store(reservations, loans);
            Queries = new Queries(Store, Time);
            Lock = new FakeLock();
            Logger = new RecordingLogger<ReservationExpiryProcessManager>();

            var services = new ServiceCollection();
            services.AddSingleton(Store);
            services.AddSingleton<ITenantContext>(new ThrowingTenantContext());
            services.AddScoped<BackgroundCommunityScope>();
            services.AddCurrentCommunity();
            services.AddScoped<ScopeMarker>();
            services.AddScoped<IReservationRepository, ScopedReservations>();
            services.AddScoped<ILoanRepository, ScopedLoans>();
            services.AddScoped<IRepository<InventoryItem, InventoryItemId>, NoItems>();
            services.AddScoped<IDomainEventCollector, DomainEventCollector>();
            services.AddScoped<IUnitOfWork, ScopedUnitOfWork>();
            services.AddScoped<IDomainEventDispatcher, RecordingDispatcher>();
            services.AddScoped(sp => new DomainEventOrchestrator(
                sp.GetRequiredService<IUnitOfWork>(),
                sp.GetRequiredService<IDomainEventDispatcher>(),
                sp.GetRequiredService<IDomainEventCollector>(),
                NullLogger<DomainEventOrchestrator>.Instance));
            services.AddScoped<IInteractor<ExpireReservationCommand, Result>, ExpireReservationCommandHandler>();
            services.AddScoped<IInteractor<SendPickupReminderCommand, Result>, SendPickupReminderCommandHandler>();
            services.AddScoped<IInteractor<SendReturnReminderCommand, Result>, SendReturnReminderCommandHandler>();
            provider = services.BuildServiceProvider();
        }

        public FakeTimeProvider Time { get; }

        public Store Store { get; }

        public Queries Queries { get; }

        public FakeLock Lock { get; }

        public RecordingLogger<ReservationExpiryProcessManager> Logger { get; }

        public Task RunAsync() =>
            new ReservationExpiryProcessManager(
                provider.GetRequiredService<IServiceScopeFactory>(), Time, Lock, Queries, Queries,
                new ReminderSchedule(TimeSpan.FromDays(1)), Logger)
                .RunOnceAsync(CancellationToken.None);
    }

    private sealed record SaveRecord(string Kind, int Id, int Community, Guid Scope);

    private sealed class Store(Reservation[] reservations, Loan[] loans)
    {
        public List<Reservation> Reservations { get; } = [.. reservations];

        public List<Loan> Loans { get; } = [.. loans];

        public List<(string Kind, int Id, int Community)> Loads { get; } = [];

        public List<SaveRecord> Saves { get; } = [];

        public List<Guid> UnitsOfWork { get; } = [];

        public List<IDomainEvent> Events { get; } = [];

        public int? FailSaveForReservation { get; set; }

        public void Reset()
        {
            Loads.Clear();
            Saves.Clear();
            UnitsOfWork.Clear();
            Events.Clear();
        }
    }

    private sealed class ScopeMarker
    {
        public Guid Id { get; } = Guid.NewGuid();
    }

    private sealed class ScopedReservations(
        Store store, ICurrentCommunity community, ScopeMarker marker, IDomainEventCollector collector)
        : IReservationRepository
    {
        public Task<Reservation?> GetByIdAsync(ReservationId id, CancellationToken cancellationToken = default)
        {
            store.Loads.Add(("R", id.Value, community.CommunityId.Value));
            return Task.FromResult(store.Reservations.FirstOrDefault(r =>
                r.Id.Equals(id) && r.CommunityId == community.CommunityId.Value));
        }

        public Task AddAsync(Reservation entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Reservation entity)
        {
            collector.Track(entity);
            store.Saves.Add(new SaveRecord("R", entity.Id.Value, community.CommunityId.Value, marker.Id));
        }

        public void Delete(Reservation entity) { }

        public Task<IReadOnlyCollection<Reservation>> GetByItemIdAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Reservation>>(
                store.Reservations.Where(r => r.ItemId == itemId && r.CommunityId == community.CommunityId.Value).ToList());
    }

    private sealed class ScopedLoans(
        Store store, ICurrentCommunity community, ScopeMarker marker, IDomainEventCollector collector)
        : ILoanRepository
    {
        public Task<Loan?> GetByIdAsync(LoanId id, CancellationToken cancellationToken = default)
        {
            store.Loads.Add(("L", id.Value, community.CommunityId.Value));
            return Task.FromResult(store.Loans.FirstOrDefault(l =>
                l.Id.Equals(id) && l.CommunityId == community.CommunityId.Value));
        }

        public Task AddAsync(Loan entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Loan entity)
        {
            collector.Track(entity);
            store.Saves.Add(new SaveRecord("L", entity.Id.Value, community.CommunityId.Value, marker.Id));
        }

        public void Delete(Loan entity) { }

        public Task<IReadOnlyCollection<Loan>> GetActiveLoansByMemberAsync(
            MemberId memberId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Loan>>([]);

        public Task<Loan?> GetActiveLoanByItemAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Loan?>(null);
    }

    private sealed class NoItems : IRepository<InventoryItem, InventoryItemId>
    {
        public Task<InventoryItem?> GetByIdAsync(InventoryItemId id, CancellationToken cancellationToken = default) =>
            Task.FromResult<InventoryItem?>(null);

        public Task AddAsync(InventoryItem entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(InventoryItem entity) { }

        public void Delete(InventoryItem entity) { }
    }

    private sealed class ScopedUnitOfWork(Store store, ScopeMarker marker) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            store.UnitsOfWork.Add(marker.Id);
            if (store.FailSaveForReservation is { } failing &&
                store.Saves.Any(s => s.Scope == marker.Id && s.Kind == "R" && s.Id == failing))
                throw new ConcurrencyConflictException("Reservations");

            return Task.FromResult(0);
        }
    }

    private sealed class RecordingDispatcher(Store store) : IDomainEventDispatcher
    {
        public ValueTask DispatchAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
        {
            store.Events.AddRange(domainEvents);
            return ValueTask.CompletedTask;
        }

        public ValueTask DispatchPostCommitAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;
    }

    private sealed class Queries(Store store, TimeProvider time) : IExpiredReservationQueries, IDueReminderQueries
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyCollection<ExpiredReservation>> GetDueAsync(
            DateTime now, int batchSize, CancellationToken cancellationToken = default)
        {
            Calls++;
            IReadOnlyCollection<ExpiredReservation> due = store.Reservations
                .Where(r => r.Status is ReservationStatus.Pending or ReservationStatus.Confirmed && r.ExpiryDate <= now)
                .OrderBy(r => r.ExpiryDate).ThenBy(r => r.Id.Value)
                .Select(r => new ExpiredReservation(r.Id, CommunityId.Create(r.CommunityId).Value))
                .ToList();
            return Task.FromResult(due);
        }

        public Task<IReadOnlyCollection<DuePickupReminder>> GetPickupRemindersDueAsync(
            DateTime now, DateTime until, int batchSize, CancellationToken cancellationToken = default)
        {
            Calls++;
            Assert.Equal(time.GetUtcNow().UtcDateTime, now);
            Assert.Equal(now.AddDays(1), until);
            IReadOnlyCollection<DuePickupReminder> due = store.Reservations
                .Where(r => r.Status is ReservationStatus.Pending or ReservationStatus.Confirmed
                    && r.PickupReminderSentAt is null && r.ExpiryDate > now && r.ExpiryDate <= until)
                .OrderBy(r => r.ExpiryDate).ThenBy(r => r.Id.Value)
                .Select(r => new DuePickupReminder(r.Id, CommunityId.Create(r.CommunityId).Value))
                .ToList();
            return Task.FromResult(due);
        }

        public Task<IReadOnlyCollection<DueReturnReminder>> GetReturnRemindersDueAsync(
            DateTime now, DateTime until, int batchSize, CancellationToken cancellationToken = default)
        {
            Calls++;
            IReadOnlyCollection<DueReturnReminder> due = store.Loans
                .Where(l => l.Status == LoanStatus.Active && l.ReturnReminderSentAt is null
                    && l.DueDate > now && l.DueDate <= until)
                .OrderBy(l => l.DueDate).ThenBy(l => l.Id.Value)
                .Select(l => new DueReturnReminder(l.Id, CommunityId.Create(l.CommunityId).Value))
                .ToList();
            return Task.FromResult(due);
        }
    }

    private sealed class FakeLock : IReservationExpiryLock
    {
        public bool HeldElsewhere { get; set; }

        public Task<IAsyncDisposable?> TryAcquireAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IAsyncDisposable?>(HeldElsewhere ? null : new Handle());

        private sealed class Handle : IAsyncDisposable
        {
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class ThrowingTenantContext : ITenantContext
    {
        public CommunityId CommunityId => throw new TenantClaimException(TenantClaimFailure.Missing);

        public bool TryGetCommunityId(out CommunityId id)
        {
            id = default!;
            return false;
        }
    }
}
