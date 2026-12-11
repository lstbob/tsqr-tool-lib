using TSQR.Common.DomainKernel;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LocationAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.Domain.Events;
using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Errors;
using TSQR.Common.Events;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Application.Events;
using TSQR.ToolLibrary.Application.Loan.Commands;
using TSQR.ToolLibrary.Application.Reservation.Commands;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.PolicyAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Services;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class ReservationQueueScenarioTests
{
    private static readonly InventoryItemId ItemId = new(1);
    private static readonly ToolId ToolId = new(1);
    private static readonly MemberId MemberA = new(1);
    private static readonly MemberId MemberB = new(2);
    private static readonly MemberId MemberC = new(3);
    private static readonly DateTime Date = new(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Position_2_cannot_confirm_pickup_before_position_1()
    {
        var a = Make(1, MemberA, 1, ReservationStatus.Pending);
        var b = Make(2, MemberB, 2, ReservationStatus.Pending);
        var repo = new FakeReservationRepository(a, b);

        var result = await ConfirmHandler(repo).ExecuteAsync(
            new ConfirmPickupCommand(b.Id, MemberB), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.IsType<DomainError>(result.Error);
        Assert.Equal(ReservationStatus.Pending, b.Status);
    }

    [Fact]
    public void EnsureNextInLine_fails_for_position_2_and_passes_for_position_1()
    {
        var a = Make(1, MemberA, 1, ReservationStatus.Confirmed);
        var b = Make(2, MemberB, 2, ReservationStatus.Pending);
        var service = new ReservationQueueService();

        Assert.IsType<DomainError>(service.EnsureNextInLine(b, [a, b]).Error);
        Assert.True(service.EnsureNextInLine(a, [a, b]).IsSuccess);
    }

    [Fact]
    public void EnsureNextInLine_ignores_terminal_reservations_ahead()
    {
        var done = Make(1, MemberA, 1, ReservationStatus.Completed);
        var cancelled = Make(2, MemberC, 1, ReservationStatus.Cancelled);
        var b = Make(3, MemberB, 2, ReservationStatus.Pending);

        Assert.True(new ReservationQueueService().EnsureNextInLine(b, [done, cancelled, b]).IsSuccess);
    }

    [Fact]
    public async Task The_next_in_line_can_confirm_pickup()
    {
        var a = Make(1, MemberA, 1, ReservationStatus.Pending);
        var b = Make(2, MemberB, 2, ReservationStatus.Pending);
        var repo = new FakeReservationRepository(a, b);

        var result = await ConfirmHandler(repo).ExecuteAsync(
            new ConfirmPickupCommand(a.Id, MemberA), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ReservationStatus.Confirmed, a.Status);
    }

    [Fact]
    public async Task A_member_can_confirm_pickup_after_the_reservation_ahead_is_cancelled()
    {
        var a = Make(1, MemberA, 1, ReservationStatus.Pending);
        var b = Make(2, MemberB, 2, ReservationStatus.Pending);
        var repo = new FakeReservationRepository(a, b);

        Assert.True(a.Cancel().IsSuccess);
        await new ReservationCancelledEventHandler(repo, new FakeInventoryRepository(MakeItem()))
            .HandleAsync(new ReservationCancelledEvent(a.Id, ItemId, MemberA), CancellationToken.None);
        Assert.Equal(1, b.QueuePosition);

        var result = await ConfirmHandler(repo).ExecuteAsync(
            new ConfirmPickupCommand(b.Id, MemberB), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ReservationStatus.Confirmed, b.Status);
    }

    [Theory]
    [InlineData(ReservationStatus.Pending)]
    [InlineData(ReservationStatus.Confirmed)]
    [InlineData(ReservationStatus.Active)]
    public async Task A_loan_completes_the_holders_open_reservation(ReservationStatus status)
    {
        var a = Make(1, MemberA, 1, status);
        var repo = new FakeReservationRepository(a);
        var loans = new FakeLoanRepository();

        var result = await LoanHandler(loans, repo, MemberA).ExecuteAsync(
            new LoanToolCommand(ItemId, MemberA, ActorMemberId: MemberA), CancellationToken.None);
        await new ItemLoanedDomainEventHandler(repo).HandleAsync(
            new ItemLoanedDomainEvent(ItemId, MemberA, Date), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(loans.AddedLoans);
        Assert.Equal(ReservationStatus.Completed, a.Status);
        Assert.DoesNotContain(repo.All, r => r.MemberId == MemberA && r.Status == ReservationStatus.Active);
    }

    [Fact]
    public async Task A_loan_leaves_the_reservations_of_other_members_unchanged()
    {
        var a = Make(1, MemberA, 1, ReservationStatus.Confirmed);
        var b = Make(2, MemberB, 2, ReservationStatus.Pending);
        var repo = new FakeReservationRepository(a, b);

        await new ItemLoanedDomainEventHandler(repo).HandleAsync(
            new ItemLoanedDomainEvent(ItemId, MemberA, Date), CancellationToken.None);

        Assert.Equal(ReservationStatus.Completed, a.Status);
        Assert.Equal(ReservationStatus.Pending, b.Status);
        Assert.DoesNotContain(b, repo.Updated);
    }

    [Fact]
    public async Task A_loan_without_a_reservation_changes_nothing()
    {
        var b = Make(2, MemberB, 1, ReservationStatus.Pending);
        var repo = new FakeReservationRepository(b);

        await new ItemLoanedDomainEventHandler(repo).HandleAsync(
            new ItemLoanedDomainEvent(ItemId, MemberA, Date), CancellationToken.None);

        Assert.Equal(ReservationStatus.Pending, b.Status);
        Assert.Empty(repo.Updated);
    }

    [Fact]
    public async Task A_member_who_is_not_first_in_the_queue_cannot_loan_the_item()
    {
        var a = Make(1, MemberA, 1, ReservationStatus.Pending);
        var b = Make(2, MemberB, 2, ReservationStatus.Pending);
        var loans = new FakeLoanRepository();

        var result = await LoanHandler(loans, new FakeReservationRepository(a, b), MemberB).ExecuteAsync(
            new LoanToolCommand(ItemId, MemberB, ActorMemberId: MemberB), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.IsType<DomainError>(result.Error);
        Assert.Empty(loans.AddedLoans);
        Assert.Equal(ReservationStatus.Pending, b.Status);
    }

    [Fact]
    public async Task A_Confirmed_reservation_of_another_member_at_the_front_blocks_the_loan()
    {
        var a = Make(1, MemberA, 1, ReservationStatus.Confirmed);
        var loans = new FakeLoanRepository();

        var result = await LoanHandler(loans, new FakeReservationRepository(a), MemberC).ExecuteAsync(
            new LoanToolCommand(ItemId, MemberC, ActorMemberId: MemberC), CancellationToken.None);

        Assert.True(result.IsFailure);
        var error = Assert.IsType<DomainError>(result.Error);
        Assert.Equal("Tool is reserved by another member.", error.Message);
        Assert.Empty(loans.AddedLoans);
    }

    [Fact]
    public async Task The_reservation_with_the_lowest_position_decides_who_is_blocked()
    {
        var b = Make(2, MemberB, 2, ReservationStatus.Confirmed);
        var a = Make(1, MemberA, 1, ReservationStatus.Confirmed);
        var loans = new FakeLoanRepository();

        var result = await LoanHandler(loans, new FakeReservationRepository(b, a), MemberA).ExecuteAsync(
            new LoanToolCommand(ItemId, MemberA, ActorMemberId: MemberA), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(loans.AddedLoans);
    }

    [Fact]
    public async Task Completing_a_reservation_moves_the_queue_up()
    {
        var a = Make(1, MemberA, 1, ReservationStatus.Active);
        var b = Make(2, MemberB, 2, ReservationStatus.Pending);
        var c = Make(3, MemberC, 3, ReservationStatus.Pending);
        var repo = new FakeReservationRepository(a, b, c);

        Assert.True(a.Complete().IsSuccess);
        var completed = Assert.IsType<ReservationCompletedEvent>(Assert.Single(a.DomainEvents));
        await new ReservationCompletedEventHandler(repo).HandleAsync(completed, CancellationToken.None);

        Assert.Equal(1, b.QueuePosition);
        Assert.Equal(2, c.QueuePosition);
        Assert.DoesNotContain(a, repo.Updated);
    }

    [Fact]
    public async Task A_cancellation_does_not_change_terminal_reservations()
    {
        var first = Make(1, MemberA, 1, ReservationStatus.Pending);
        var second = Make(2, MemberB, 2, ReservationStatus.Pending);
        var done = Make(3, MemberC, 3, ReservationStatus.Completed);
        var fourth = Make(4, new MemberId(4), 4, ReservationStatus.Pending);
        var repo = new FakeReservationRepository(first, second, done, fourth);

        Assert.True(first.Cancel().IsSuccess);
        await new ReservationCancelledEventHandler(repo, new FakeInventoryRepository(MakeItem()))
            .HandleAsync(new ReservationCancelledEvent(first.Id, ItemId, MemberA), CancellationToken.None);

        Assert.Equal(1, second.QueuePosition);
        Assert.Equal(3, fourth.QueuePosition);
        Assert.Equal(3, done.QueuePosition);
        Assert.DoesNotContain(done, repo.Updated);
        Assert.DoesNotContain(first, repo.Updated);
    }

    [Fact]
    public void ShiftQueueBehind_moves_only_open_reservations_and_returns_them()
    {
        var leaving = Make(1, MemberA, 1, ReservationStatus.Completed);
        var open = Make(2, MemberB, 2, ReservationStatus.Pending);
        var terminal = Make(3, MemberC, 3, ReservationStatus.Cancelled);

        var moved = new ReservationQueueService().ShiftQueueBehind([leaving, open, terminal], leaving);

        Assert.Same(open, Assert.Single(moved));
        Assert.Equal(1, open.QueuePosition);
        Assert.Equal(3, terminal.QueuePosition);
    }

    [Fact]
    public void A_new_reservation_takes_the_position_after_the_highest_open_position()
    {
        var reservations = new[]
        {
            Make(1, MemberA, 1, ReservationStatus.Pending),
            Make(2, MemberB, 3, ReservationStatus.Confirmed),
            Make(3, MemberC, 5, ReservationStatus.Completed),
        };

        Assert.Equal(4, new ReservationQueueService().CalculateNextQueuePosition(reservations));
    }

    [Fact]
    public void The_first_reservation_of_an_item_takes_position_1()
    {
        Assert.Equal(1, new ReservationQueueService().CalculateNextQueuePosition([]));
        Assert.Equal(1, new ReservationQueueService().CalculateNextQueuePosition(
            [Make(1, MemberA, 4, ReservationStatus.Cancelled)]));
    }

    [Theory]
    [InlineData(ReservationStatus.Pending)]
    [InlineData(ReservationStatus.Confirmed)]
    [InlineData(ReservationStatus.Active)]
    public void CompleteOnLoan_completes_open_reservations_and_raises_the_event(ReservationStatus status)
    {
        var reservation = Make(1, MemberA, 1, status);

        Assert.True(reservation.CompleteOnLoan().IsSuccess);

        Assert.Equal(ReservationStatus.Completed, reservation.Status);
        var raised = Assert.IsType<ReservationCompletedEvent>(Assert.Single(reservation.DomainEvents));
        Assert.Equal(ItemId, raised.ItemId);
        Assert.Equal(MemberA, raised.MemberId);
    }

    [Theory]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Completed)]
    public void CompleteOnLoan_rejects_terminal_reservations(ReservationStatus status)
    {
        var reservation = Make(1, MemberA, 1, status);

        Assert.IsType<DomainError>(reservation.CompleteOnLoan().Error);
        Assert.Empty(reservation.DomainEvents);
    }

    [Fact]
    public async Task A_return_does_not_notify_the_holder_whose_reservation_completed_on_loan()
    {
        var a = Make(1, MemberA, 1, ReservationStatus.Confirmed);
        var b = Make(2, MemberB, 2, ReservationStatus.Pending);
        var repo = new FakeReservationRepository(a, b);
        var itemLoaned = new ItemLoanedDomainEvent(ItemId, MemberA, Date);
        await new ItemLoanedDomainEventHandler(repo).HandleAsync(itemLoaned, CancellationToken.None);
        await new ReservationCompletedEventHandler(repo).HandleAsync(
            Assert.IsType<ReservationCompletedEvent>(Assert.Single(a.DomainEvents)), CancellationToken.None);
        a.ClearDomainEvents();
        Assert.Equal(1, b.QueuePosition);

        await new ToolReturnedEventHandler(new FakeLoanRepository(), repo).HandleAsync(
            new ToolReturnedEvent(ItemId, MemberA, Condition.Good), CancellationToken.None);

        var notice = Assert.IsType<NextInLineNotificationEvent>(Assert.Single(b.DomainEvents));
        Assert.Equal(MemberB, notice.NextMemberId);
        Assert.Empty(a.DomainEvents);
    }

    private static Reservation Make(int id, MemberId member, int position, ReservationStatus status) =>
        Reservation.Create(
            new ReservationId(id), ItemId, member, Date.AddMinutes(id), Date.AddDays(14),
            status, status != ReservationStatus.Pending, position);

    private static InventoryItem MakeItem(ItemStatus status = ItemStatus.Available) =>
        InventoryItem.Create(ItemId, ToolId, MemberA, Date.AddDays(-10), "SN-001", status,
            Condition.Good, currentHolderId: null, lastBorrowedDate: null, communityId: 1);

    private static DomainEventOrchestrator Orchestrator() =>
        new(new NoopUnitOfWork(), new NoopDispatcher(), new DomainEventCollector(),
            NullLogger<DomainEventOrchestrator>.Instance);

    private static ConfirmPickupCommandHandler ConfirmHandler(FakeReservationRepository repo) =>
        new(repo, Orchestrator());

    private static LoanToolCommandHandler LoanHandler(
        FakeLoanRepository loans, FakeReservationRepository reservations, MemberId borrower)
    {
        var member = Member.Create(borrower, "Alice", "", "Smith", 30, "1 Main St", "alice@example.com",
            "555-0100", MemberStatus.Active, isVerified: true, verifiedByAdminId: new MemberId(99),
            verificationDate: DateTime.UtcNow, communityId: 1);
        var tool = Tool.Create(ToolId, "Cordless Drill", "18V cordless drill",
            Manufacturer.Create(new ManufacturerId(1), "Acme", communityId: 1), ToolType.PowerTool, AmortizationRate.Low);
        var policy = Policy.Create(new PolicyId(1), ToolType.PowerTool, locationId: null, "Power tools",
            "Default", lateFeePerDay: 1m, maxLoanDurationDays: 7, maxRenewalCount: 2,
            maxLoanReservationDays: 14).Value;
        return new LoanToolCommandHandler(
            new FakeRepository<Member, MemberId>(member), loans,
            new FakeRepository<InventoryItem, InventoryItemId>(MakeItem(ItemStatus.Reserved)),
            new FakeToolRepository(tool), new FakePolicyRepository(policy), reservations,
            new FakeCurrentCommunity(1), Orchestrator());
    }

    private class FakeRepository<TEntity, TId>(TEntity entity) : IRepository<TEntity, TId>
        where TEntity : Entity<TId>, IAggregateRoot
        where TId : notnull
    {
        public Task<TEntity?> GetByIdAsync(TId id, CancellationToken cancellationToken = default) =>
            Task.FromResult<TEntity?>(entity.Id.Equals(id) ? entity : null);

        public Task AddAsync(TEntity e, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(TEntity e) { }

        public void Delete(TEntity e) { }
    }

    private sealed class FakeInventoryRepository(InventoryItem item)
        : FakeRepository<InventoryItem, InventoryItemId>(item);

    private sealed class FakeReservationRepository : IReservationRepository
    {
        private readonly List<Reservation> reservations;

        public FakeReservationRepository(params Reservation[] reservations) =>
            this.reservations = [.. reservations];

        public IReadOnlyCollection<Reservation> All => reservations;

        public List<Reservation> Updated { get; } = [];

        public Task<Reservation?> GetByIdAsync(ReservationId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(reservations.FirstOrDefault(r => r.Id.Equals(id)));

        public Task AddAsync(Reservation entity, CancellationToken cancellationToken = default)
        {
            reservations.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Reservation entity) => Updated.Add(entity);

        public void Delete(Reservation entity) => reservations.Remove(entity);

        public Task<IReadOnlyCollection<Reservation>> GetByItemIdAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Reservation>>(
                reservations.Where(r => r.ItemId == itemId).ToList());
    }

    private sealed class FakeLoanRepository : ILoanRepository
    {
        public List<Loan> AddedLoans { get; } = [];

        public Task<Loan?> GetByIdAsync(LoanId id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Loan?>(null);

        public Task AddAsync(Loan entity, CancellationToken cancellationToken = default)
        {
            AddedLoans.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Loan entity) { }

        public void Delete(Loan entity) { }

        public Task<IReadOnlyCollection<Loan>> GetActiveLoansByMemberAsync(
            MemberId memberId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Loan>>([]);

        public Task<Loan?> GetActiveLoanByItemAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Loan?>(null);

        public Task<decimal> GetOutstandingFineBalanceAsync(
            MemberId memberId, CancellationToken cancellationToken = default) => Task.FromResult(0m);
    }

    private sealed class FakeToolRepository(Tool tool) : FakeRepository<Tool, ToolId>(tool), IToolRepository;

    private sealed class FakePolicyRepository(Policy policy) : IPolicyRepository
    {
        public Task<Policy?> GetByIdAsync(PolicyId id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Policy?>(null);

        public Task<Policy?> GetByToolTypeAsync(
            ToolType toolType, LocationId? locationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Policy?>(policy);

        public Task AddAsync(Policy entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Policy entity) { }

        public void Delete(Policy entity) { }
    }

    private sealed class NoopUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
    }

    private sealed class NoopDispatcher : IDomainEventDispatcher
    {
        public ValueTask DispatchAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;

        public ValueTask DispatchPostCommitAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;
    }
}
