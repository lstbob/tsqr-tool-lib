using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Errors;
using TSQR.Common.Events;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Application.Events;
using TSQR.ToolLibrary.Application.Reservation.Commands;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.PolicyAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public sealed class ReservationCreatedEventIdTests
{
    private const int Community = 1;
    private static readonly MemberId BorrowerId = new(7);
    private static readonly InventoryItemId ItemId = new(1);
    private static readonly ToolId ToolId = new(1);
    private static readonly DateTime Date = new(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc);

    private static Reservation NewReservation() =>
        Reservation.Create(ItemId, BorrowerId, Date, maxLoanReservationDays: 14, communityId: Community, queuePosition: 2).Value;

    [Fact]
    public void Creating_a_reservation_raises_no_event()
    {
        var result = Reservation.Create(ItemId, BorrowerId, Date, maxLoanReservationDays: 14);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.DomainEvents);
    }

    [Fact]
    public void A_saved_reservation_raises_the_event_with_its_assigned_id()
    {
        var reservation = NewReservation();
        reservation.SetAssignedId(new ReservationId(42));

        var result = reservation.MarkCreated();

        Assert.True(result.IsSuccess);
        var raised = Assert.IsType<ReservationCreatedDomainEvent>(Assert.Single(reservation.DomainEvents));
        Assert.Equal(42, raised.ReservationId.Value);
        Assert.Equal(reservation.ItemId, raised.ItemId);
        Assert.Equal(reservation.MemberId, raised.MemberId);
        Assert.Equal(reservation.ReservationDate, raised.ReservationDate);
        Assert.Equal(reservation.QueuePosition, raised.QueuePosition);
    }

    [Fact]
    public void Marking_a_saved_reservation_as_created_twice_raises_one_event()
    {
        var reservation = NewReservation();
        reservation.SetAssignedId(new ReservationId(42));

        reservation.MarkCreated();
        var second = reservation.MarkCreated();

        Assert.True(second.IsSuccess);
        Assert.Single(reservation.DomainEvents.OfType<ReservationCreatedDomainEvent>());
    }

    [Fact]
    public void An_unsaved_reservation_cannot_be_marked_as_created()
    {
        var reservation = NewReservation();

        var result = reservation.MarkCreated();

        Assert.True(result.IsFailure);
        Assert.IsType<DomainError>(result.Error);
        Assert.Empty(reservation.DomainEvents);
    }

    [Fact]
    public async Task The_reserve_command_dispatches_the_event_with_the_saved_id()
    {
        var log = new List<string>();
        var dispatcher = new LoggingDispatcher(log);
        var reservations = new AssigningReservationRepository(7);
        var handler = NewHandler(reservations, new LoggingUow(log), dispatcher);

        var result = await handler.ExecuteAsync(
            new ReserveToolCommand(ItemId, BorrowerId, Date, ActorMemberId: BorrowerId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Value.Value);
        var raised = Assert.Single(dispatcher.Events.OfType<ReservationCreatedDomainEvent>());
        Assert.NotEqual(0, raised.ReservationId.Value);
        Assert.Equal(result.Value, raised.ReservationId);
        Assert.Equal(["dispatch", "commit"], log);
    }

    [Fact]
    public async Task The_reserve_command_returns_the_error_and_commits_nothing_when_the_id_is_not_assigned()
    {
        var log = new List<string>();
        var dispatcher = new LoggingDispatcher(log);
        var reservations = new AssigningReservationRepository(null);
        var handler = NewHandler(reservations, new LoggingUow(log), dispatcher);

        var result = await handler.ExecuteAsync(
            new ReserveToolCommand(ItemId, BorrowerId, Date, ActorMemberId: BorrowerId),
            CancellationToken.None);

        Assert.IsType<DomainError>(result.Error);
        Assert.Empty(dispatcher.Events);
        Assert.DoesNotContain("commit", log);
    }

    [Fact]
    public async Task The_first_reservation_still_holds_an_available_item()
    {
        var item = MakeItem();
        var inventory = new StoreRepository<InventoryItem, InventoryItemId>(i => i.CommunityId, null, item);
        var reservation = NewReservationAt(1);
        reservation.SetAssignedId(new ReservationId(9));
        var handler = new ReservationCreatedDomainEventHandler(inventory);

        await handler.HandleAsync(
            new ReservationCreatedDomainEvent(
                reservation.Id, reservation.ItemId, reservation.MemberId, reservation.ReservationDate, 1),
            CancellationToken.None);

        Assert.Equal(ItemStatus.Reserved, item.Status);
        Assert.Equal(1, inventory.UpdateCount);
    }

    private static Reservation NewReservationAt(int position) =>
        Reservation.Create(ItemId, BorrowerId, Date, 14, Community, position).Value;

    private static ReserveToolCommandHandler NewHandler(
        AssigningReservationRepository reservations, IUnitOfWork uow, IDomainEventDispatcher dispatcher) =>
        new(
            reservationRepository: reservations,
            inventoryRepository: new StoreRepository<InventoryItem, InventoryItemId>(i => i.CommunityId, null, MakeItem()),
            memberRepository: new StoreRepository<Member, MemberId>(m => m.CommunityId, new FakeCurrentCommunity(Community), MakeMember()),
            toolRepository: new ConstantToolRepository(MakeTool()),
            policyRepository: new ConstantPolicyRepository(MakePolicy()),
            currentCommunity: new FakeCurrentCommunity(Community),
            orchestrator: new DomainEventOrchestrator(
                uow, dispatcher, new DomainEventCollector(), NullLogger<DomainEventOrchestrator>.Instance));

    private static Member MakeMember() =>
        Member.Create(
            BorrowerId, "alice@example.com", "555-0100", MemberStatus.Active,
            isVerified: true, verifiedByAdminId: new MemberId(99),
            verificationDate: DateTime.UtcNow, communityId: Community);

    private static InventoryItem MakeItem() =>
        InventoryItem.Create(
            ItemId, ToolId, BorrowerId, DateTime.UtcNow.AddDays(-10), "SN-001",
            ItemStatus.Available, Condition.Good, currentHolderId: null,
            lastBorrowedDate: null, communityId: Community);

    private static Tool MakeTool() =>
        Tool.Create(
            ToolId, "Cordless Drill", "18V cordless drill",
            Manufacturer.Create(new ManufacturerId(1), "Acme", Community),
            ToolType.PowerTool, AmortizationRate.Low, communityId: Community);

    private static Policy MakePolicy() =>
        Policy.Create(
            new PolicyId(1), ToolType.PowerTool, locationId: null, "Power tools",
            "Default power-tool policy", lateFeePerDay: 1m, maxLoanDurationDays: 7,
            maxRenewalCount: 2, maxLoanReservationDays: 14).Value;

    private sealed class AssigningReservationRepository(int? assignedId)
        : StoreRepository<Reservation, ReservationId>(r => r.CommunityId, scope: null), IReservationRepository
    {
        public override Task AddAsync(Reservation entity, CancellationToken cancellationToken = default)
        {
            if (assignedId is { } id)
                entity.SetAssignedId(new ReservationId(id));
            return base.AddAsync(entity, cancellationToken);
        }

        public Task<IReadOnlyCollection<Reservation>> GetByItemIdAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Reservation>>(Array.Empty<Reservation>());
    }

    private sealed class LoggingUow(List<string> log) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            log.Add("commit");
            return Task.FromResult(0);
        }
    }

    private sealed class LoggingDispatcher(List<string> log) : IDomainEventDispatcher
    {
        public List<IDomainEvent> Events { get; } = [];

        public ValueTask DispatchAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
        {
            log.Add("dispatch");
            Events.AddRange(domainEvents);
            return ValueTask.CompletedTask;
        }

        public ValueTask DispatchPostCommitAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;
    }
}
