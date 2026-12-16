using TSQR.ToolLibrary.Application.Events;
using TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class LoanOverdueFineAccrualHandlerTests
{
    private static readonly MemberId Holder = new(7);
    private static readonly InventoryItemId Item = new(1);
    private static readonly DateTime Now = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task The_first_fine_opens_a_fine_account_in_EUR()
    {
        var accounts = new FakeFineAccountRepository();
        var handler = new LoanOverdueFineAccrualHandler(accounts);

        await handler.HandleAsync(Event(11, 4.00m), CancellationToken.None);

        var account = Assert.Single(accounts.Added);
        Assert.Empty(accounts.Updated);
        Assert.Equal(Holder, account.MemberId);
        Assert.Equal(1, account.CommunityId);
        Assert.Equal("EUR", account.Currency);
        Assert.Equal(4.00m, account.Balance.Amount);
        var entry = Assert.Single(account.Entries);
        Assert.Equal(FineLedgerEntryKind.Accrued, entry.Kind);
        Assert.Equal(new LoanId(11), entry.LoanId);
    }

    [Fact]
    public async Task A_fine_is_appended_to_an_existing_account()
    {
        var existing = FineAccount.Create(Holder, 1, "EUR").Value;
        existing.Accrue(new LoanId(10), Money.Create(3m, "EUR").Value, Now);
        var accounts = new FakeFineAccountRepository(existing);
        var handler = new LoanOverdueFineAccrualHandler(accounts);

        await handler.HandleAsync(Event(11, 4.00m), CancellationToken.None);

        Assert.Empty(accounts.Added);
        Assert.Same(existing, Assert.Single(accounts.Updated));
        Assert.Equal(7.00m, existing.Balance.Amount);
        Assert.Equal(2, existing.Entries.Count);
    }

    [Fact]
    public async Task A_zero_fine_records_nothing()
    {
        var accounts = new FakeFineAccountRepository();
        var handler = new LoanOverdueFineAccrualHandler(accounts);

        await handler.HandleAsync(Event(11, 0m), CancellationToken.None);

        Assert.Empty(accounts.Added);
        Assert.Empty(accounts.Updated);
    }

    [Fact]
    public async Task A_loan_cannot_accrue_a_fine_twice()
    {
        var existing = FineAccount.Create(Holder, 1, "EUR").Value;
        existing.Accrue(new LoanId(11), Money.Create(4m, "EUR").Value, Now);
        var accounts = new FakeFineAccountRepository(existing);
        var handler = new LoanOverdueFineAccrualHandler(accounts);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.HandleAsync(Event(11, 4.00m), CancellationToken.None));

        Assert.Equal(4m, existing.Balance.Amount);
        Assert.Empty(accounts.Updated);
    }

    [Fact]
    public async Task A_late_return_accrues_the_fine_on_the_fine_account()
    {
        var returnEvent = new ToolReturnedEvent(Item, Holder, Condition.Good);
        var returnedAt = returnEvent.OccurredOn;
        var loan = Loan.Rehydrate(
            new LoanId(10), Holder, returnedAt.AddDays(-10), returnedAt.AddDays(-3), Item, LoanStatus.Active,
            returnedDate: null, fineAccrued: 0m, lateFeePerDay: 2.50m, renewalCount: 0, communityId: 1);
        var loans = new ReturnLoanRepository(loan);
        var returned = new ToolReturnedEventHandler(loans, new NoReservations());
        var accounts = new FakeFineAccountRepository(FineAccount.Create(Holder, 1, "EUR").Value);

        await returned.HandleAsync(returnEvent, CancellationToken.None);
        var overdue = Assert.IsType<LoanOverdueDomainEvent>(Assert.Single(loan.DomainEvents));
        await new LoanOverdueFineAccrualHandler(accounts).HandleAsync(overdue, CancellationToken.None);

        var account = Assert.Single(accounts.Updated);
        var entry = Assert.Single(account.Entries);
        Assert.Equal(FineLedgerEntryKind.Accrued, entry.Kind);
        Assert.Equal(7.50m, entry.Amount.Amount);
        Assert.Equal(loan.Id, entry.LoanId);
        Assert.Equal(7.50m, account.Balance.Amount);
    }

    [Fact]
    public async Task A_return_before_the_due_date_records_no_fine_entry()
    {
        var returnEvent = new ToolReturnedEvent(Item, Holder, Condition.Good);
        var returnedAt = returnEvent.OccurredOn;
        var loan = Loan.Rehydrate(
            new LoanId(10), Holder, returnedAt.AddDays(-1), returnedAt.AddDays(3), Item, LoanStatus.Active,
            returnedDate: null, fineAccrued: 0m, lateFeePerDay: 2.50m, renewalCount: 0, communityId: 1);
        var returned = new ToolReturnedEventHandler(new ReturnLoanRepository(loan), new NoReservations());

        await returned.HandleAsync(returnEvent, CancellationToken.None);

        Assert.Empty(loan.DomainEvents);
    }

    private static LoanOverdueDomainEvent Event(int loanId, decimal fine) =>
        new(new LoanId(loanId), Item, TimeSpan.FromDays(2), Holder, fine, 1);

    private sealed class ReturnLoanRepository(Loan loan) : ILoanRepository
    {
        public Task<Loan?> GetByIdAsync(LoanId id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Loan?>(loan);

        public Task AddAsync(Loan entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Loan entity) { }

        public void Delete(Loan entity) { }

        public Task<IReadOnlyCollection<Loan>> GetActiveLoansByMemberAsync(
            MemberId memberId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Loan>>([loan]);

        public Task<Loan?> GetActiveLoanByItemAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Loan?>(loan);
    }

    private sealed class NoReservations : IReservationRepository
    {
        public Task<Reservation?> GetByIdAsync(ReservationId id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Reservation?>(null);

        public Task AddAsync(Reservation entity, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(Reservation entity) { }

        public void Delete(Reservation entity) { }

        public Task<IReadOnlyCollection<Reservation>> GetByItemIdAsync(
            InventoryItemId itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Reservation>>([]);
    }
}
