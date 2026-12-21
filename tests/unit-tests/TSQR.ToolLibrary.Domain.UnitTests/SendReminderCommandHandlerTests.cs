using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Errors;
using TSQR.Common.Events;
using TSQR.ToolLibrary.Application;
using TSQR.ToolLibrary.Application.Loan.Commands;
using TSQR.ToolLibrary.Application.Reservation.Commands;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class SendReminderCommandHandlerTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Lead = TimeSpan.FromDays(1);

    [Fact]
    public async Task Pickup_reminder_loads_updates_and_commits_once_through_the_orchestrator()
    {
        var reservation = MakeReservation(ReservationStatus.Pending, Now.AddHours(23));
        var reservations = new Reservations(reservation);
        var env = new Env();

        var result = await new SendPickupReminderCommandHandler(reservations, env.Orchestrator)
            .ExecuteAsync(new SendPickupReminderCommand(reservation.Id, Now, Lead), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(Now, reservation.PickupReminderSentAt);
        Assert.Equal(1, reservations.Updates);
        Assert.Equal(1, env.Saves);
        Assert.IsType<PickupDueReminderEvent>(Assert.Single(env.Dispatched));
    }

    [Fact]
    public async Task Pickup_reminder_for_a_missing_reservation_returns_not_found()
    {
        var reservations = new Reservations(null);
        var env = new Env();

        var result = await new SendPickupReminderCommandHandler(reservations, env.Orchestrator)
            .ExecuteAsync(new SendPickupReminderCommand(new ReservationId(9), Now, Lead), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.IsType<NotFoundError>(result.Error);
        Assert.Equal(0, reservations.Updates);
        Assert.Equal(0, env.Saves);
    }

    [Fact]
    public async Task Pickup_reminder_that_the_domain_refuses_returns_the_error_and_does_not_save()
    {
        var reservation = MakeReservation(ReservationStatus.Pending, Now.AddDays(5));
        var reservations = new Reservations(reservation);
        var env = new Env();

        var result = await new SendPickupReminderCommandHandler(reservations, env.Orchestrator)
            .ExecuteAsync(new SendPickupReminderCommand(reservation.Id, Now, Lead), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ExpiryDate", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Equal(0, reservations.Updates);
        Assert.Equal(0, env.Saves);
        Assert.Empty(env.Dispatched);
    }

    [Fact]
    public async Task Return_reminder_loads_updates_and_commits_once_through_the_orchestrator()
    {
        var loan = MakeLoan(LoanStatus.Active, Now.AddHours(23));
        var loans = new Loans(loan);
        var env = new Env();

        var result = await new SendReturnReminderCommandHandler(loans, env.Orchestrator)
            .ExecuteAsync(new SendReturnReminderCommand(loan.Id, Now, Lead), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(Now, loan.ReturnReminderSentAt);
        Assert.Equal(1, loans.Updates);
        Assert.Equal(1, env.Saves);
        Assert.IsType<ReturnReminderEvent>(Assert.Single(env.Dispatched));
    }

    [Fact]
    public async Task Return_reminder_for_a_missing_loan_returns_not_found()
    {
        var loans = new Loans(null);
        var env = new Env();

        var result = await new SendReturnReminderCommandHandler(loans, env.Orchestrator)
            .ExecuteAsync(new SendReturnReminderCommand(new LoanId(9), Now, Lead), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.IsType<NotFoundError>(result.Error);
        Assert.Equal(0, loans.Updates);
        Assert.Equal(0, env.Saves);
    }

    [Fact]
    public async Task Return_reminder_that_the_domain_refuses_returns_the_error_and_does_not_save()
    {
        var loan = MakeLoan(LoanStatus.Returned, Now.AddHours(23));
        var loans = new Loans(loan);
        var env = new Env();

        var result = await new SendReturnReminderCommandHandler(loans, env.Orchestrator)
            .ExecuteAsync(new SendReturnReminderCommand(loan.Id, Now, Lead), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Status", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Equal(0, loans.Updates);
        Assert.Equal(0, env.Saves);
        Assert.Empty(env.Dispatched);
    }

    private static Reservation MakeReservation(ReservationStatus status, DateTime expiry) =>
        Reservation.Create(
            new ReservationId(1), new InventoryItemId(2), new MemberId(3),
            Now.AddDays(-14), expiry, status, status != ReservationStatus.Pending, 1, communityId: 1);

    private static Loan MakeLoan(LoanStatus status, DateTime due) =>
        Loan.Rehydrate(
            new LoanId(1), new MemberId(3), due.AddDays(-7), due, new InventoryItemId(2), status,
            null, 0m, 1m, 0, 1);

    private sealed class Env
    {
        private readonly Uow uow = new();
        private readonly Dispatcher dispatcher = new();

        public Env() =>
            Orchestrator = new DomainEventOrchestrator(
                uow, dispatcher, new DomainEventCollector(), NullLogger<DomainEventOrchestrator>.Instance);

        public DomainEventOrchestrator Orchestrator { get; }

        public int Saves => uow.Saves;

        public List<IDomainEvent> Dispatched => dispatcher.Events;
    }

    private sealed class Uow : IUnitOfWork
    {
        public int Saves { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saves++;
            return Task.FromResult(0);
        }
    }

    private sealed class Dispatcher : IDomainEventDispatcher
    {
        public List<IDomainEvent> Events { get; } = [];

        public ValueTask DispatchAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
        {
            Events.AddRange(domainEvents);
            return ValueTask.CompletedTask;
        }

        public ValueTask DispatchPostCommitAsync(
            IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;
    }

    private sealed class Reservations(Reservation? reservation) : IReservationRepository
    {
        public int Updates { get; private set; }

        public Task<Reservation?> GetByIdAsync(ReservationId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(reservation is not null && reservation.Id.Equals(id) ? reservation : null);

        public Task AddAsync(Reservation entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Reservation entity) => Updates++;

        public void Delete(Reservation entity) { }

        public Task<IReadOnlyCollection<Reservation>> GetByItemIdAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Reservation>>([]);
    }

    private sealed class Loans(Loan? loan) : ILoanRepository
    {
        public int Updates { get; private set; }

        public Task<Loan?> GetByIdAsync(LoanId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(loan is not null && loan.Id.Equals(id) ? loan : null);

        public Task AddAsync(Loan entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Loan entity) => Updates++;

        public void Delete(Loan entity) { }

        public Task<IReadOnlyCollection<Loan>> GetActiveLoansByMemberAsync(
            MemberId memberId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Loan>>([]);

        public Task<Loan?> GetActiveLoanByItemAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Loan?>(null);
    }
}
