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
using TSQR.ToolLibrary.Application.Reservation.Commands;
using TSQR.ToolLibrary.Application.Reservation.Expiry;
using TSQR.ToolLibrary.Application.Security;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.WebApi.Security;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class ReservationExpiryProcessManagerTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Run_expires_due_reservations_using_fake_time_provider()
    {
        var a = World.Make(1, 1, 1, ReservationStatus.Pending, Now.AddDays(-1));
        var b = World.Make(2, 2, 2, ReservationStatus.Confirmed, Now);
        var c = World.Make(3, 3, 3, ReservationStatus.Pending, Now.AddSeconds(1));
        var d = World.Make(4, 4, 4, ReservationStatus.Active, Now.AddDays(-19));
        var world = new World([a, b, c, d], []);

        await world.RunAsync();

        Assert.Equal(ReservationStatus.Cancelled, a.Status);
        Assert.Equal(ReservationStatus.Cancelled, b.Status);
        Assert.Equal(ReservationStatus.Pending, c.Status);
        Assert.Equal(ReservationStatus.Active, d.Status);
        Assert.Equal(2, world.Store.Loads.Count);
        Assert.Equal(2, world.Store.UnitsOfWork.Count);
        Assert.Equal(2, world.Store.UnitsOfWork.Distinct().Count());
        Assert.Contains(world.Store.Saves, s => s.Id.Equals(a.Id));
        Assert.Contains(world.Store.Saves, s => s.Id.Equals(b.Id));
    }

    [Fact]
    public async Task Reservation_not_yet_due_is_left_open()
    {
        var a = World.Make(1, 1, 1, ReservationStatus.Pending, Now.AddSeconds(1));
        var world = new World([a], []);

        await world.RunAsync();

        Assert.Equal(ReservationStatus.Pending, a.Status);
        Assert.Empty(world.Store.Saves);
    }

    [Fact]
    public async Task Run_moves_the_queue_up_and_notifies_only_the_new_first_in_line()
    {
        var a = World.Make(1, 1, 1, ReservationStatus.Pending, Now.AddDays(-1));
        var b = World.Make(2, 2, 2, ReservationStatus.Pending, Now.AddDays(10));
        var c = World.Make(3, 3, 3, ReservationStatus.Pending, Now.AddDays(11));
        var item = World.Item(ItemStatus.Reserved);
        var world = new World([a, b, c], [item]);

        await world.RunAsync();

        Assert.Equal(ReservationStatus.Cancelled, a.Status);
        Assert.Equal(1, b.QueuePosition);
        Assert.Equal(2, c.QueuePosition);
        Assert.Equal([b.MemberId], world.Store.Notified);
        Assert.Equal(ItemStatus.Reserved, item.Status);
    }

    [Fact]
    public async Task Run_releases_the_item_when_the_only_reservation_expires()
    {
        var a = World.Make(1, 1, 1, ReservationStatus.Confirmed, Now.AddDays(-1));
        var item = World.Item(ItemStatus.Reserved);
        var world = new World([a], [item]);

        await world.RunAsync();

        Assert.Equal(ReservationStatus.Cancelled, a.Status);
        Assert.Equal(ItemStatus.Available, item.Status);
    }

    [Fact]
    public async Task Second_run_at_same_time_changes_nothing()
    {
        var a = World.Make(1, 1, 1, ReservationStatus.Pending, Now.AddDays(-1));
        var b = World.Make(2, 2, 2, ReservationStatus.Pending, Now.AddDays(10));
        var item = World.Item(ItemStatus.Reserved);
        var world = new World([a, b], [item]);
        await world.RunAsync();
        world.Store.ResetCounters();

        await world.RunAsync();

        Assert.Empty(world.Store.Saves);
        Assert.Empty(world.Store.UnitsOfWork);
        Assert.Equal(0, world.Store.ReservationUpdates);
        Assert.Equal(0, world.Store.ItemUpdates);
        Assert.Equal(1, b.QueuePosition);
        Assert.Equal(ItemStatus.Reserved, item.Status);
    }

    [Fact]
    public async Task Each_reservation_runs_in_scope_of_its_own_community()
    {
        var a = World.Make(1, 1, 1, ReservationStatus.Pending, Now.AddDays(-1), communityId: 1);
        var b = World.Make(2, 2, 2, ReservationStatus.Pending, Now.AddDays(-1), communityId: 2);
        var world = new World([a, b], []);

        await world.RunAsync();

        Assert.Equal(ReservationStatus.Cancelled, a.Status);
        Assert.Equal(ReservationStatus.Cancelled, b.Status);
        Assert.Contains((a.Id, 1), world.Store.Loads);
        Assert.Contains((b.Id, 2), world.Store.Loads);
        Assert.Contains(world.Store.Saves, s => s.Id.Equals(a.Id) && s.Community == 1);
        Assert.Contains(world.Store.Saves, s => s.Id.Equals(b.Id) && s.Community == 2);
    }

    [Fact]
    public async Task Run_does_nothing_when_lock_is_held_elsewhere()
    {
        var a = World.Make(1, 1, 1, ReservationStatus.Pending, Now.AddDays(-1));
        var world = new World([a], []) { LockHeldElsewhere = true };

        await world.RunAsync();

        Assert.Equal(ReservationStatus.Pending, a.Status);
        Assert.Empty(world.Store.Loads);
        Assert.Empty(world.Store.Saves);
        Assert.Equal(0, world.Queries.Calls);
    }

    [Fact]
    public async Task Run_releases_the_lock_when_it_finishes()
    {
        var world = new World([World.Make(1, 1, 1, ReservationStatus.Pending, Now.AddDays(-1))], []);

        await world.RunAsync();

        Assert.Equal(1, world.Lock.Acquired);
        Assert.Equal(1, world.Lock.Released);
    }

    [Fact]
    public async Task Failure_on_one_reservation_does_not_stop_the_others()
    {
        var a = World.Make(1, 1, 1, ReservationStatus.Pending, Now.AddDays(-2));
        var b = World.Make(2, 2, 2, ReservationStatus.Pending, Now.AddDays(-1));
        var world = new World([a, b], []);
        world.Store.FailSaveFor = a.Id;

        await world.RunAsync();

        Assert.Equal(ReservationStatus.Cancelled, b.Status);
        Assert.Contains(world.Logger.Entries, e =>
            e.Level >= LogLevel.Warning && e.Exception is ConcurrencyConflictException);
    }

    private sealed class World
    {
        private readonly FakeTimeProvider time = new(new DateTimeOffset(Now));
        private readonly ServiceProvider provider;

        public World(Reservation[] reservations, InventoryItem[] items)
        {
            Store = new Store(reservations, items);
            Queries = new DueQueries(Store, time);
            Lock = new FakeLock();
            Logger = new RecordingLogger<ReservationExpiryProcessManager>();

            var services = new ServiceCollection();
            services.AddSingleton(Store);
            services.AddSingleton<ITenantContext>(new ThrowingTenantContext());
            services.AddScoped<BackgroundCommunityScope>();
            services.AddCurrentCommunity();
            services.AddScoped<ScopeMarker>();
            services.AddScoped<IReservationRepository, ScopedReservations>();
            services.AddScoped<IRepository<InventoryItem, InventoryItemId>, ScopedItems>();
            services.AddScoped<IDomainEventCollector, DomainEventCollector>();
            services.AddScoped<IUnitOfWork, ScopedUnitOfWork>();
            services.AddScoped<IDomainEventDispatcher, RoutingDispatcher>();
            services.AddScoped(sp => new DomainEventOrchestrator(
                sp.GetRequiredService<IUnitOfWork>(),
                sp.GetRequiredService<IDomainEventDispatcher>(),
                sp.GetRequiredService<IDomainEventCollector>(),
                NullLogger<DomainEventOrchestrator>.Instance));
            services.AddScoped<IInteractor<ExpireReservationCommand, Result>, ExpireReservationCommandHandler>();
            provider = services.BuildServiceProvider();
        }

        public Store Store { get; }

        public DueQueries Queries { get; }

        public FakeLock Lock { get; }

        public RecordingLogger<ReservationExpiryProcessManager> Logger { get; }

        public bool LockHeldElsewhere { get => Lock.HeldElsewhere; set => Lock.HeldElsewhere = value; }

        public Task RunAsync() =>
            new ReservationExpiryProcessManager(
                provider.GetRequiredService<IServiceScopeFactory>(), time, Lock, Queries, new NoReminders(),
                new ReminderSchedule(TimeSpan.FromDays(1)), Logger)
                .RunOnceAsync(CancellationToken.None);

        public static Reservation Make(
            int id, int member, int position, ReservationStatus status, DateTime expiry, int communityId = 1) =>
            Reservation.Create(
                new ReservationId(id), new InventoryItemId(1), new MemberId(member), Now.AddDays(-14), expiry,
                status, status != ReservationStatus.Pending, position, communityId);

        public static InventoryItem Item(ItemStatus status) =>
            InventoryItem.Create(new InventoryItemId(1), new ToolId(1), new MemberId(1), Now.AddDays(-100), "SN-1",
                status, Condition.Good, currentHolderId: null, lastBorrowedDate: null, communityId: 1);
    }

    private sealed record SaveRecord(ReservationId Id, int Community, Guid Scope);

    private sealed class Store(Reservation[] reservations, InventoryItem[] items)
    {
        public List<Reservation> Reservations { get; } = [.. reservations];

        public List<InventoryItem> Items { get; } = [.. items];

        public List<(ReservationId Id, int Community)> Loads { get; } = [];

        public List<SaveRecord> Saves { get; } = [];

        public List<Guid> UnitsOfWork { get; } = [];

        public List<MemberId> Notified { get; } = [];

        public int ReservationUpdates { get; set; }

        public int ItemUpdates { get; set; }

        public ReservationId? FailSaveFor { get; set; }

        public void ResetCounters()
        {
            Loads.Clear();
            Saves.Clear();
            UnitsOfWork.Clear();
            Notified.Clear();
            ReservationUpdates = 0;
            ItemUpdates = 0;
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
            store.Loads.Add((id, community.CommunityId.Value));
            return Task.FromResult(store.Reservations.FirstOrDefault(r =>
                r.Id.Equals(id) && r.CommunityId == community.CommunityId.Value));
        }

        public Task AddAsync(Reservation entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Reservation entity)
        {
            collector.Track(entity);
            store.ReservationUpdates++;
            store.Saves.Add(new SaveRecord(entity.Id, community.CommunityId.Value, marker.Id));
        }

        public void Delete(Reservation entity) { }

        public Task<IReadOnlyCollection<Reservation>> GetByItemIdAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Reservation>>(
                store.Reservations.Where(r => r.ItemId == itemId && r.CommunityId == community.CommunityId.Value).ToList());
    }

    private sealed class ScopedItems(Store store, IDomainEventCollector collector) : IRepository<InventoryItem, InventoryItemId>
    {
        public Task<InventoryItem?> GetByIdAsync(InventoryItemId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(store.Items.FirstOrDefault(i => i.Id.Equals(id)));

        public Task AddAsync(InventoryItem entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(InventoryItem entity)
        {
            collector.Track(entity);
            store.ItemUpdates++;
        }

        public void Delete(InventoryItem entity) { }
    }

    private sealed class ScopedUnitOfWork(Store store, ScopeMarker marker) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            store.UnitsOfWork.Add(marker.Id);
            if (store.FailSaveFor is { } failing &&
                store.Saves.Any(s => s.Scope == marker.Id && s.Id.Equals(failing)))
                throw new ConcurrencyConflictException("Reservations");

            return Task.FromResult(0);
        }
    }

    private sealed class RoutingDispatcher(
        IReservationRepository reservations,
        IRepository<InventoryItem, InventoryItemId> items,
        Store store) : IDomainEventDispatcher
    {
        public async ValueTask DispatchAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
        {
            foreach (var domainEvent in domainEvents)
            {
                switch (domainEvent)
                {
                    case TSQR.ToolLibrary.Domain.Events.ReservationExpiredEvent expired:
                        await new ReservationExpiredEventHandler(reservations, items)
                            .HandleAsync(expired, cancellationToken);
                        break;
                    case TSQR.ToolLibrary.Domain.Events.NextInLineNotificationEvent notice:
                        store.Notified.Add(notice.NextMemberId);
                        break;
                }
            }
        }

        public ValueTask DispatchPostCommitAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;
    }

    private sealed class DueQueries(Store store, TimeProvider time) : IExpiredReservationQueries
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyCollection<ExpiredReservation>> GetDueAsync(
            DateTime now, int batchSize, CancellationToken cancellationToken = default)
        {
            Calls++;
            Assert.Equal(time.GetUtcNow().UtcDateTime, now);
            IReadOnlyCollection<ExpiredReservation> due = store.Reservations
                .Where(r => r.Status is ReservationStatus.Pending or ReservationStatus.Confirmed && r.ExpiryDate <= now)
                .OrderBy(r => r.ExpiryDate).ThenBy(r => r.Id.Value)
                .Select(r => new ExpiredReservation(r.Id, CommunityId.Create(r.CommunityId).Value))
                .ToList();
            return Task.FromResult(due);
        }
    }

    private sealed class NoReminders : IDueReminderQueries
    {
        public Task<IReadOnlyCollection<DuePickupReminder>> GetPickupRemindersDueAsync(
            DateTime now, DateTime until, int batchSize, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<DuePickupReminder>>([]);

        public Task<IReadOnlyCollection<DueReturnReminder>> GetReturnRemindersDueAsync(
            DateTime now, DateTime until, int batchSize, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<DueReturnReminder>>([]);
    }

    private sealed class FakeLock : IReservationExpiryLock
    {
        public bool HeldElsewhere { get; set; }

        public int Acquired { get; private set; }

        public int Released { get; private set; }

        public Task<IAsyncDisposable?> TryAcquireAsync(CancellationToken cancellationToken = default)
        {
            if (HeldElsewhere)
                return Task.FromResult<IAsyncDisposable?>(null);

            Acquired++;
            return Task.FromResult<IAsyncDisposable?>(new Handle(this));
        }

        private sealed class Handle(FakeLock owner) : IAsyncDisposable
        {
            public ValueTask DisposeAsync()
            {
                owner.Released++;
                return ValueTask.CompletedTask;
            }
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
