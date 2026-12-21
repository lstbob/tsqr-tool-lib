using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using TSQR.Common.DomainKernel;
using TSQR.Common.Events;
using TSQR.Common.Interactors;
using TSQR.Common.Messaging;
using TSQR.Common.Results;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Application.Events;
using TSQR.ToolLibrary.Application.IntegrationEvents;
using TSQR.ToolLibrary.Application.Loan.Commands;
using TSQR.ToolLibrary.Application.Reservation.Commands;
using TSQR.ToolLibrary.Application.Reservation.Expiry;
using TSQR.ToolLibrary.Application.Security;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class ReminderOutboxTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Lead = TimeSpan.FromDays(1);
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task A_pickup_reminder_adds_one_integration_event_to_the_outbox()
    {
        var reservation = Res(1, 1, ReservationStatus.Pending, Utc("2026-12-21T09:00:00Z"));
        var world = new World([reservation], []);

        var result = await world.SendPickupAsync(reservation.Id);

        Assert.True(result.IsSuccess);
        var message = Assert.Single(world.Db.Outbox);
        Assert.Equal("tool-library.pickup-due-reminder", message.EventType);
        var payload = JsonSerializer.Deserialize<PickupDueReminderIntegrationEvent>(message.Payload, Web)!;
        Assert.Equal(reservation.Id.Value, payload.ReservationId);
        Assert.Equal(reservation.ItemId.Value, payload.ItemId);
        Assert.Equal(reservation.MemberId.Value, payload.MemberId);
        Assert.Equal(Utc("2026-12-21T09:00:00Z"), payload.ExpiryDate.ToUniversalTime());
        Assert.Equal(reservation.CommunityId, payload.CommunityId);
        Assert.Equal(reservation.CommunityId, message.CommunityId);
        Assert.Equal(Now, world.Db.PickupSentAt[reservation.Id.Value]);
        Assert.Equal(Now, reservation.PickupReminderSentAt);
    }

    [Fact]
    public async Task A_return_reminder_adds_one_integration_event_to_the_outbox()
    {
        var loan = Ln(1, 1, LoanStatus.Active, Utc("2026-12-21T09:00:00Z"));
        var world = new World([], [loan]);

        var result = await world.SendReturnAsync(loan.Id);

        Assert.True(result.IsSuccess);
        var message = Assert.Single(world.Db.Outbox);
        Assert.Equal("tool-library.return-reminder", message.EventType);
        var payload = JsonSerializer.Deserialize<ReturnReminderIntegrationEvent>(message.Payload, Web)!;
        Assert.Equal(loan.Id.Value, payload.LoanId);
        Assert.Equal(loan.ItemId.Value, payload.ItemId);
        Assert.Equal(loan.MemberId.Value, payload.BorrowerId);
        Assert.Equal(Utc("2026-12-21T09:00:00Z"), payload.DueDate.ToUniversalTime());
        Assert.Equal(loan.CommunityId, payload.CommunityId);
        Assert.Equal(loan.CommunityId, message.CommunityId);
        Assert.Equal(Now, world.Db.ReturnSentAt[loan.Id.Value]);
        Assert.Equal(Now, loan.ReturnReminderSentAt);
    }

    [Fact]
    public async Task The_reservation_expiry_process_writes_one_message_for_each_due_reminder()
    {
        var r1 = Res(1, 1, ReservationStatus.Pending, Utc("2026-12-21T09:00:00Z"));
        var l1 = Ln(1, 2, LoanStatus.Active, Utc("2026-12-21T08:00:00Z"));
        var world = new World([r1], [l1]);

        await world.RunProcessAsync();

        Assert.Equal(2, world.Db.Outbox.Count);
        var pickup = Assert.Single(world.Db.Outbox, m => m.EventType == "tool-library.pickup-due-reminder");
        Assert.Equal(r1.Id.Value, JsonSerializer.Deserialize<PickupDueReminderIntegrationEvent>(pickup.Payload, Web)!.ReservationId);
        var ret = Assert.Single(world.Db.Outbox, m => m.EventType == "tool-library.return-reminder");
        Assert.Equal(l1.Id.Value, JsonSerializer.Deserialize<ReturnReminderIntegrationEvent>(ret.Payload, Web)!.LoanId);
    }

    [Fact]
    public async Task A_rolled_back_pickup_reminder_leaves_the_outbox_empty()
    {
        var reservation = Res(1, 1, ReservationStatus.Pending, Utc("2026-12-21T09:00:00Z"));
        var world = new World([reservation], []);
        world.Db.FailCommitWith = new ConcurrencyConflictException("Reservations");

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => world.SendPickupAsync(reservation.Id));

        Assert.Empty(world.Db.Outbox);
        Assert.False(world.Db.PickupSentAt.ContainsKey(reservation.Id.Value));
    }

    [Fact]
    public async Task A_rolled_back_return_reminder_leaves_the_outbox_empty()
    {
        var loan = Ln(1, 1, LoanStatus.Active, Utc("2026-12-21T09:00:00Z"));
        var world = new World([], [loan]);
        world.Db.FailCommitWith = new ConcurrencyConflictException("Loans");

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => world.SendReturnAsync(loan.Id));

        Assert.Empty(world.Db.Outbox);
        Assert.False(world.Db.ReturnSentAt.ContainsKey(loan.Id.Value));
    }

    [Fact]
    public async Task A_failure_while_writing_the_outbox_message_rolls_back_the_reminder()
    {
        var reservation = Res(1, 1, ReservationStatus.Pending, Utc("2026-12-21T09:00:00Z"));
        var world = new World([reservation], []);
        world.Db.FailEnqueue = true;

        await Assert.ThrowsAnyAsync<Exception>(() => world.SendPickupAsync(reservation.Id));

        Assert.Equal(0, world.Db.Commits);
        Assert.Empty(world.Db.Outbox);
        Assert.False(world.Db.PickupSentAt.ContainsKey(reservation.Id.Value));
    }

    [Fact]
    public async Task A_later_run_adds_no_further_outbox_message()
    {
        var r1 = Res(1, 1, ReservationStatus.Pending, Utc("2026-12-21T09:00:00Z"));
        var l1 = Ln(1, 1, LoanStatus.Active, Utc("2026-12-21T08:00:00Z"));
        var world = new World([r1], [l1]);
        await world.RunProcessAsync();
        world.Time.Advance(TimeSpan.FromHours(1));

        await world.RunProcessAsync();

        Assert.Equal(2, world.Db.Outbox.Count);
    }

    [Fact]
    public void The_reminder_events_have_outbox_handlers()
    {
        var services = new ServiceCollection();
        services.AddDomainEventFeatures();

        Assert.Contains(services, d =>
            d.ServiceType == typeof(IDomainEventHandler<PickupDueReminderEvent>)
            && d.ImplementationType == typeof(PickupDueReminderOutboxHandler));
        Assert.Contains(services, d =>
            d.ServiceType == typeof(IDomainEventHandler<ReturnReminderEvent>)
            && d.ImplementationType == typeof(ReturnReminderOutboxHandler));
    }

    [Fact]
    public async Task The_pickup_handler_publishes_one_mapped_integration_event_and_propagates_bus_failures()
    {
        var bus = new RecordingBus();
        var handler = new PickupDueReminderOutboxHandler(bus);

        await handler.HandleAsync(
            new PickupDueReminderEvent(new ReservationId(4), new InventoryItemId(5), new MemberId(6), Now, 9),
            CancellationToken.None);

        var published = Assert.IsType<PickupDueReminderIntegrationEvent>(Assert.Single(bus.Published));
        Assert.Equal((4, 5, 6, Now, 9), (published.ReservationId, published.ItemId, published.MemberId, published.ExpiryDate, published.CommunityId));

        bus.Fail = true;
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await handler.HandleAsync(
            new PickupDueReminderEvent(new ReservationId(4), new InventoryItemId(5), new MemberId(6), Now, 9),
            CancellationToken.None));
    }

    [Fact]
    public async Task The_return_handler_publishes_one_mapped_integration_event_and_propagates_bus_failures()
    {
        var bus = new RecordingBus();
        var handler = new ReturnReminderOutboxHandler(bus);

        await handler.HandleAsync(
            new ReturnReminderEvent(new LoanId(4), new InventoryItemId(5), new MemberId(6), Now, 9),
            CancellationToken.None);

        var published = Assert.IsType<ReturnReminderIntegrationEvent>(Assert.Single(bus.Published));
        Assert.Equal((4, 5, 6, Now, 9), (published.LoanId, published.ItemId, published.BorrowerId, published.DueDate, published.CommunityId));

        bus.Fail = true;
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await handler.HandleAsync(
            new ReturnReminderEvent(new LoanId(4), new InventoryItemId(5), new MemberId(6), Now, 9),
            CancellationToken.None));
    }

    private static DateTime Utc(string value) =>
        DateTime.Parse(value, null, System.Globalization.DateTimeStyles.AdjustToUniversal);

    private static Reservation Res(int id, int community, ReservationStatus status, DateTime expiry) =>
        Reservation.Create(
            new ReservationId(id), new InventoryItemId(id), new MemberId(id + 10), Now.AddDays(-14), expiry,
            status, status != ReservationStatus.Pending, 1, community);

    private static Loan Ln(int id, int community, LoanStatus status, DateTime due) =>
        Loan.Rehydrate(
            new LoanId(id), new MemberId(id + 20), due.AddDays(-7), due, new InventoryItemId(id + 100),
            status, null, 0m, 1m, 0, community);

    private sealed class Db
    {
        public List<OutboxMessage> Outbox { get; } = [];
        public Dictionary<int, DateTime> PickupSentAt { get; } = [];
        public Dictionary<int, DateTime> ReturnSentAt { get; } = [];
        public int Commits { get; set; }
        public Exception? FailCommitWith { get; set; }
        public bool FailEnqueue { get; set; }
    }

    private sealed class Pending
    {
        public List<OutboxMessage> Messages { get; } = [];
        public List<Action> Writes { get; } = [];
    }

    private sealed class World
    {
        private readonly ServiceProvider provider;
        private readonly Reservation[] reservations;
        private readonly Loan[] loans;

        public World(Reservation[] reservations, Loan[] loans)
        {
            this.reservations = reservations;
            this.loans = loans;
            Db = new Db();
            Time = new FakeTimeProvider(new DateTimeOffset(Now));

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(Db);
            services.AddSingleton(reservations);
            services.AddSingleton(loans);
            services.AddScoped<Pending>();
            services.AddScoped<BackgroundCommunityScope>();
            services.AddDomainEventFeatures();
            services.AddScoped<IOutboxStore, PendingOutboxStore>();
            services.AddScoped<ICrossDomainEventBus, OutboxCrossDomainEventBus>();
            services.AddScoped<IUnitOfWork, FakeUnitOfWork>();
            services.AddScoped<IReservationRepository, FakeReservations>();
            services.AddScoped<ILoanRepository, FakeLoans>();
            services.AddScoped<IInteractor<SendPickupReminderCommand, Result>, SendPickupReminderCommandHandler>();
            services.AddScoped<IInteractor<SendReturnReminderCommand, Result>, SendReturnReminderCommandHandler>();
            services.AddScoped<IInteractor<ExpireReservationCommand, Result>, NoopExpire>();
            provider = services.BuildServiceProvider();
        }

        public Db Db { get; }

        public FakeTimeProvider Time { get; }

        public async Task<Result> SendPickupAsync(ReservationId id)
        {
            using var scope = provider.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IInteractor<SendPickupReminderCommand, Result>>()
                .ExecuteAsync(new SendPickupReminderCommand(id, Now, Lead), CancellationToken.None);
        }

        public async Task<Result> SendReturnAsync(LoanId id)
        {
            using var scope = provider.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IInteractor<SendReturnReminderCommand, Result>>()
                .ExecuteAsync(new SendReturnReminderCommand(id, Now, Lead), CancellationToken.None);
        }

        public Task RunProcessAsync()
        {
            var queries = new Queries(reservations, loans);
            return new ReservationExpiryProcessManager(
                provider.GetRequiredService<IServiceScopeFactory>(), Time, new FreeLock(), queries, queries,
                new ReminderSchedule(Lead), NullLogger<ReservationExpiryProcessManager>.Instance)
                .RunOnceAsync(CancellationToken.None);
        }
    }

    private sealed class PendingOutboxStore(Db db, Pending pending) : IOutboxStore
    {
        public Task EnqueueAsync(OutboxMessage message, CancellationToken cancellationToken = default)
        {
            if (db.FailEnqueue)
                throw new InvalidOperationException("outbox unavailable");
            pending.Messages.Add(message);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyCollection<OutboxMessage>> DequeueAsync(
            int batchSize, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<OutboxMessage>>([]);

        public Task MarkProcessedAsync(Guid eventId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task MarkFailedAsync(Guid eventId, string error, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeUnitOfWork(Db db, Pending pending) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (db.FailCommitWith is { } failure)
                throw failure;
            db.Commits++;
            db.Outbox.AddRange(pending.Messages);
            foreach (var write in pending.Writes)
                write();
            return Task.FromResult(0);
        }
    }

    private sealed class FakeReservations(
        Reservation[] all, Pending pending, Db db, IDomainEventCollector collector) : IReservationRepository
    {
        public Task<Reservation?> GetByIdAsync(ReservationId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(all.FirstOrDefault(r => r.Id.Equals(id)));

        public Task AddAsync(Reservation entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Reservation entity)
        {
            collector.Track(entity);
            var sent = entity.PickupReminderSentAt;
            if (sent is { } at)
                pending.Writes.Add(() => db.PickupSentAt[entity.Id.Value] = at);
        }

        public void Delete(Reservation entity) { }

        public Task<IReadOnlyCollection<Reservation>> GetByItemIdAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Reservation>>([]);
    }

    private sealed class FakeLoans(
        Loan[] all, Pending pending, Db db, IDomainEventCollector collector) : ILoanRepository
    {
        public Task<Loan?> GetByIdAsync(LoanId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(all.FirstOrDefault(l => l.Id.Equals(id)));

        public Task AddAsync(Loan entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Loan entity)
        {
            collector.Track(entity);
            var sent = entity.ReturnReminderSentAt;
            if (sent is { } at)
                pending.Writes.Add(() => db.ReturnSentAt[entity.Id.Value] = at);
        }

        public void Delete(Loan entity) { }

        public Task<IReadOnlyCollection<Loan>> GetActiveLoansByMemberAsync(
            MemberId memberId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Loan>>([]);

        public Task<Loan?> GetActiveLoanByItemAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Loan?>(null);
    }

    private sealed class NoopExpire : IInteractor<ExpireReservationCommand, Result>
    {
        public Task<Result> ExecuteAsync(ExpireReservationCommand command, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());
    }

    private sealed class Queries(Reservation[] reservations, Loan[] loans) : IExpiredReservationQueries, IDueReminderQueries
    {
        public Task<IReadOnlyCollection<ExpiredReservation>> GetDueAsync(
            DateTime now, int batchSize, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<ExpiredReservation>>([]);

        public Task<IReadOnlyCollection<DuePickupReminder>> GetPickupRemindersDueAsync(
            DateTime now, DateTime until, int batchSize, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<DuePickupReminder>>(reservations
                .Where(r => r.PickupReminderSentAt is null && r.ExpiryDate > now && r.ExpiryDate <= until)
                .Select(r => new DuePickupReminder(r.Id, CommunityId.Create(r.CommunityId).Value))
                .ToList());

        public Task<IReadOnlyCollection<DueReturnReminder>> GetReturnRemindersDueAsync(
            DateTime now, DateTime until, int batchSize, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<DueReturnReminder>>(loans
                .Where(l => l.ReturnReminderSentAt is null && l.DueDate > now && l.DueDate <= until)
                .Select(l => new DueReturnReminder(l.Id, CommunityId.Create(l.CommunityId).Value))
                .ToList());
    }

    private sealed class FreeLock : IReservationExpiryLock
    {
        public Task<IAsyncDisposable?> TryAcquireAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IAsyncDisposable?>(new Handle());

        private sealed class Handle : IAsyncDisposable
        {
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class RecordingBus : ICrossDomainEventBus
    {
        public List<IIntegrationEvent> Published { get; } = [];

        public bool Fail { get; set; }

        public Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
            where TEvent : class, IIntegrationEvent
        {
            if (Fail)
                throw new InvalidOperationException("bus down");
            Published.Add(integrationEvent);
            return Task.CompletedTask;
        }
    }
}
