using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Errors;
using TSQR.Common.Events;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Application.Events;
using TSQR.ToolLibrary.Application.Loan.Commands;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LocationAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.PolicyAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class LoanReturnTests
{
    private static readonly MemberId HolderId = new(7);
    private static readonly InventoryItemId ItemId = new(1);
    private static readonly ToolId ToolId = new(1);
    private static readonly DateTime Now = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task A_return_ends_the_active_loan_of_the_item()
    {
        var returnEvent = ReturnEvent();
        var loan = MakeLoan(returnEvent.OccurredOn.AddDays(5));
        var loans = new FakeLoanRepository(loan);
        var handler = new ToolReturnedEventHandler(loans, new FakeReservationRepository());

        await handler.HandleAsync(returnEvent, CancellationToken.None);

        Assert.NotEqual(LoanStatus.Active, loan.Status);
        Assert.NotEqual(default, loan.ReturnedDate);
        Assert.Equal(returnEvent.OccurredOn, loan.ReturnedDate);
        Assert.Equal(1, loans.UpdateCallCount);
        Assert.Same(loan, loans.Updated.Single());
    }

    [Fact]
    public async Task A_late_return_records_the_fine_from_the_loans_late_fee_per_day()
    {
        var returnEvent = ReturnEvent();
        var loan = MakeLoan(returnEvent.OccurredOn.AddDays(-3), lateFeePerDay: 2.50m);
        var loans = new FakeLoanRepository(loan);
        var handler = new ToolReturnedEventHandler(loans, new FakeReservationRepository());

        await handler.HandleAsync(returnEvent, CancellationToken.None);

        Assert.Equal(LoanStatus.Overdue, loan.Status);
        Assert.Equal(7.50m, loan.FineAccrued);
        Assert.Equal(returnEvent.OccurredOn, loan.ReturnedDate);
        Assert.Equal(1, loans.UpdateCallCount);
    }

    [Fact]
    public async Task A_late_return_rounds_partial_days_up()
    {
        var returnEvent = ReturnEvent();
        var loan = MakeLoan(returnEvent.OccurredOn.AddDays(-2).AddHours(-1), lateFeePerDay: 2.50m);
        var handler = new ToolReturnedEventHandler(new FakeLoanRepository(loan), new FakeReservationRepository());

        await handler.HandleAsync(returnEvent, CancellationToken.None);

        Assert.Equal(7.50m, loan.FineAccrued);
    }

    [Fact]
    public async Task An_on_time_return_records_no_fine()
    {
        var returnEvent = ReturnEvent();
        var loan = MakeLoan(returnEvent.OccurredOn.AddDays(5), lateFeePerDay: 2.50m);
        var loans = new FakeLoanRepository(loan);
        var handler = new ToolReturnedEventHandler(loans, new FakeReservationRepository());

        await handler.HandleAsync(returnEvent, CancellationToken.None);

        Assert.Equal(LoanStatus.Returned, loan.Status);
        Assert.Equal(0m, loan.FineAccrued);
        Assert.Equal(returnEvent.OccurredOn, loan.ReturnedDate);
        Assert.Equal(1, loans.UpdateCallCount);
    }

    [Fact]
    public async Task A_return_with_no_active_loan_still_succeeds()
    {
        var loans = new FakeLoanRepository(null);
        var handler = new ToolReturnedEventHandler(loans, new FakeReservationRepository());

        await handler.HandleAsync(ReturnEvent(), CancellationToken.None);

        Assert.Equal(0, loans.UpdateCallCount);
    }

    [Fact]
    public async Task A_return_still_notifies_the_next_reservation_in_line_after_ending_the_loan()
    {
        var loan = MakeLoan(DateTime.UtcNow.AddDays(5));
        var reservation = Reservation.Create(
            new ReservationId(1),
            ItemId,
            new MemberId(21),
            Now,
            Now.AddDays(14),
            ReservationStatus.Pending,
            isConfirmed: false,
            queuePosition: 1,
            communityId: 1);
        var reservations = new FakeReservationRepository(reservation);
        var handler = new ToolReturnedEventHandler(new FakeLoanRepository(loan), reservations);

        await handler.HandleAsync(ReturnEvent(), CancellationToken.None);

        Assert.Equal(LoanStatus.Returned, loan.Status);
        Assert.Same(reservation, Assert.Single(reservations.Updated));
        Assert.Contains(reservation.DomainEvents, e => e is NextInLineNotificationEvent);
    }

    [Fact]
    public void EndLoan_sets_the_returned_date_when_the_loan_is_overdue()
    {
        var loan = MakeLoan(Now.AddDays(-2));

        var result = loan.EndLoan(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(LoanStatus.Overdue, loan.Status);
        Assert.Equal(Now, loan.ReturnedDate);
    }

    [Fact]
    public void EndLoan_sets_the_returned_date_when_the_loan_is_on_time()
    {
        var loan = MakeLoan(Now.AddDays(2));

        var result = loan.EndLoan(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(LoanStatus.Returned, loan.Status);
        Assert.Equal(Now, loan.ReturnedDate);
    }

    [Fact]
    public async Task A_member_can_loan_the_item_again_after_returning_it()
    {
        var loan = MakeLoan(DateTime.UtcNow.AddDays(5));
        var loans = new FakeLoanRepository(loan);
        var returned = new ToolReturnedEventHandler(loans, new FakeReservationRepository());
        await returned.HandleAsync(ReturnEvent(), CancellationToken.None);

        var orchestrator = new DomainEventOrchestrator(
            new NoopUnitOfWork(),
            new NoopDispatcher(),
            new DomainEventCollector(),
            NullLogger<DomainEventOrchestrator>.Instance);
        var handler = new LoanToolCommandHandler(
            new FakeMemberRepository(MakeMember()),
            loans,
            new FakeInventoryRepository(MakeItem()),
            new FakeToolRepository(MakeTool()),
            new FakePolicyRepository(MakePolicy()),
            new FakeReservationRepository(),
            new FakeCurrentCommunity(1),
            orchestrator);

        var result = await handler.ExecuteAsync(
            new LoanToolCommand(ItemId, HolderId, ActorMemberId: HolderId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(loans.AddedLoans);
    }

    [Fact]
    public void Marking_an_active_loan_as_not_returned_before_the_due_date()
    {
        var loan = MakeLoan(Now.AddDays(5));

        var result = loan.MarkNotReturned(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(LoanStatus.NotReturned, loan.Status);
        Assert.NotEqual(LoanStatus.Returned, loan.Status);
        Assert.Equal(0m, loan.FineAccrued);
    }

    [Fact]
    public void Marking_an_overdue_loan_as_not_returned_records_the_fine()
    {
        var loan = MakeLoan(Now.AddDays(-4), lateFeePerDay: 1.50m);

        var result = loan.MarkNotReturned(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(LoanStatus.NotReturned, loan.Status);
        Assert.Equal(6.00m, loan.FineAccrued);
    }

    [Theory]
    [InlineData(LoanStatus.Returned)]
    [InlineData(LoanStatus.Overdue)]
    [InlineData(LoanStatus.Lost)]
    [InlineData(LoanStatus.NotReturned)]
    public void A_loan_that_is_not_active_cannot_be_marked_as_not_returned(LoanStatus status)
    {
        var loan = MakeLoan(Now.AddDays(-4), status: status, fineAccrued: 2m);

        var result = loan.MarkNotReturned(Now);

        Assert.True(result.IsFailure);
        Assert.IsType<DomainError>(result.Error);
        Assert.Equal(status, loan.Status);
        Assert.Equal(2m, loan.FineAccrued);
    }

    [Fact]
    public async Task MarkLoanAsNotReturned_saves_a_loan_with_status_NotReturned()
    {
        var loan = MakeLoan(Now.AddDays(5));
        var repository = new FakeLoanRepository(loan);
        var handler = new MarkLoanAsNotReturnedCommandHandler(repository, NewOrchestrator());

        var result = await handler.ExecuteAsync(new MarkLoanAsNotReturnedCommand(loan.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(LoanStatus.NotReturned, loan.Status);
        Assert.Equal(1, repository.UpdateCallCount);
    }

    [Fact]
    public async Task MarkLoanAsNotReturned_returns_not_found_for_a_missing_loan()
    {
        var repository = new FakeLoanRepository(null);
        var handler = new MarkLoanAsNotReturnedCommandHandler(repository, NewOrchestrator());

        var result = await handler.ExecuteAsync(new MarkLoanAsNotReturnedCommand(new LoanId(404)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.IsType<NotFoundError>(result.Error);
        Assert.Equal(0, repository.UpdateCallCount);
    }

    private static DomainEventOrchestrator NewOrchestrator() =>
        new(new NoopUnitOfWork(), new NoopDispatcher(), new DomainEventCollector(), NullLogger<DomainEventOrchestrator>.Instance);

    private static ToolReturnedEvent ReturnEvent() =>
        new(ItemId, HolderId, Condition.Good);

    private static Loan MakeLoan(
        DateTime dueDate,
        decimal lateFeePerDay = 1m,
        LoanStatus status = LoanStatus.Active,
        decimal fineAccrued = 0m) =>
        Loan.Rehydrate(
            new LoanId(10),
            HolderId,
            checkoutDate: dueDate.AddDays(-7),
            dueDate,
            ItemId,
            status,
            returnedDate: null,
            fineAccrued: fineAccrued,
            lateFeePerDay: lateFeePerDay,
            renewalCount: 0,
            communityId: 1);

    private static Member MakeMember() =>
        Member.Create(
            HolderId, "Alice", "", "Smith", 30, "1 Main St", "alice@example.com", "555-0100",
            MemberStatus.Active, isVerified: true, verifiedByAdminId: new MemberId(99),
            verificationDate: DateTime.UtcNow, communityId: 1);

    private static InventoryItem MakeItem() =>
        InventoryItem.Create(
            ItemId, ToolId, HolderId, DateTime.UtcNow.AddDays(-10), "SN-001",
            ItemStatus.Available, Condition.Good, currentHolderId: null, lastBorrowedDate: null, communityId: 1);

    private static Tool MakeTool() =>
        Tool.Create(
            ToolId, "Cordless Drill", "18V cordless drill",
            Manufacturer.Create(new ManufacturerId(1), "Acme", communityId: 1), ToolType.PowerTool, AmortizationRate.Low);

    private static Policy MakePolicy()
    {
        var result = Policy.Create(
            new PolicyId(1), ToolType.PowerTool, locationId: null, "Power tools", "Default power-tool policy",
            lateFeePerDay: 1m, maxLoanDurationDays: 7, maxRenewalCount: 2, maxLoanReservationDays: 14);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private sealed class FakeLoanRepository(Loan? loan) : ILoanRepository
    {
        public int UpdateCallCount => Updated.Count;
        public List<Loan> Updated { get; } = [];
        public List<Loan> AddedLoans { get; } = [];

        public Task<Loan?> GetByIdAsync(LoanId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(loan is not null && id == loan.Id ? loan : null);

        public Task AddAsync(Loan entity, CancellationToken cancellationToken = default)
        {
            AddedLoans.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Loan entity) => Updated.Add(entity);

        public void Delete(Loan entity) { }

        public Task<IReadOnlyCollection<Loan>> GetActiveLoansByMemberAsync(
            MemberId memberId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Loan>>(
                loan is not null && loan.Status == LoanStatus.Active && loan.MemberId == memberId ? [loan] : []);

        public Task<Loan?> GetActiveLoanByItemAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult(loan is not null && loan.Status == LoanStatus.Active && loan.ItemId == itemId ? loan : null);

        public Task<decimal> GetOutstandingFineBalanceAsync(
            MemberId memberId, CancellationToken cancellationToken = default) =>
            Task.FromResult(0m);
    }

    private sealed class FakeReservationRepository(params Reservation[] reservations) : IReservationRepository
    {
        public List<Reservation> Updated { get; } = [];

        public Task<Reservation?> GetByIdAsync(ReservationId id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Reservation?>(null);

        public Task AddAsync(Reservation entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Reservation entity) => Updated.Add(entity);

        public void Delete(Reservation entity) { }

        public Task<IReadOnlyCollection<Reservation>> GetByItemIdAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Reservation>>(reservations);
    }

    private sealed class FakeMemberRepository(Member member) : IRepository<Member, MemberId>
    {
        public Task<Member?> GetByIdAsync(MemberId id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Member?>(id == member.Id ? member : null);

        public Task AddAsync(Member entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Member entity) { }

        public void Delete(Member entity) { }
    }

    private sealed class FakeInventoryRepository(InventoryItem item) : IRepository<InventoryItem, InventoryItemId>
    {
        public Task<InventoryItem?> GetByIdAsync(InventoryItemId id, CancellationToken cancellationToken = default) =>
            Task.FromResult<InventoryItem?>(id == item.Id ? item : null);

        public Task AddAsync(InventoryItem entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(InventoryItem entity) { }

        public void Delete(InventoryItem entity) { }
    }

    private sealed class FakeToolRepository(Tool tool) : IToolRepository
    {
        public Task<Tool?> GetByIdAsync(ToolId id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Tool?>(id == tool.Id ? tool : null);

        public Task AddAsync(Tool entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Tool entity) { }

        public void Delete(Tool entity) { }
    }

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
