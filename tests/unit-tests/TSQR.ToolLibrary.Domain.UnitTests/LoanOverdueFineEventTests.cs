using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class LoanOverdueFineEventTests
{
    private static readonly MemberId Holder = new(7);
    private static readonly InventoryItemId Item = new(1);
    private static readonly DateTime Now = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_late_return_raises_one_overdue_event_that_carries_the_fine()
    {
        var loan = MakeLoan(Now.AddDays(-3), lateFeePerDay: 2.50m);

        Assert.True(loan.EndLoan(Now).IsSuccess);

        var overdue = Assert.IsType<LoanOverdueDomainEvent>(Assert.Single(loan.DomainEvents));
        Assert.Equal(loan.Id, overdue.LoanId);
        Assert.Equal(Holder, overdue.MemberId);
        Assert.Equal(7.50m, overdue.FineAccrued);
        Assert.Equal(1, overdue.CommunityId);
    }

    [Fact]
    public void A_loan_marked_as_not_returned_after_the_due_date_raises_the_overdue_event()
    {
        var loan = MakeLoan(Now.AddDays(-2), lateFeePerDay: 1m);

        Assert.True(loan.MarkNotReturned(Now).IsSuccess);

        var overdue = Assert.IsType<LoanOverdueDomainEvent>(Assert.Single(loan.DomainEvents));
        Assert.Equal(loan.Id, overdue.LoanId);
        Assert.Equal(Item, overdue.ItemId);
        Assert.Equal(Holder, overdue.MemberId);
        Assert.Equal(2.00m, overdue.FineAccrued);
        Assert.Equal(1, overdue.CommunityId);
        Assert.Equal(TimeSpan.FromDays(2), overdue.OverdueTime);
    }

    [Fact]
    public void An_item_lost_after_the_due_date_raises_the_overdue_event()
    {
        var loan = MakeLoan(Now.AddDays(-2), lateFeePerDay: 1m);

        Assert.True(loan.MarkItemLost(Now).IsSuccess);

        var overdue = Assert.IsType<LoanOverdueDomainEvent>(Assert.Single(loan.DomainEvents));
        Assert.Equal(Holder, overdue.MemberId);
        Assert.Equal(2.00m, overdue.FineAccrued);
        Assert.Equal(TimeSpan.FromDays(2), overdue.OverdueTime);
    }

    [Fact]
    public void A_return_before_the_due_date_raises_no_event()
    {
        var loan = MakeLoan(Now.AddDays(3));

        Assert.True(loan.EndLoan(Now).IsSuccess);

        Assert.Empty(loan.DomainEvents);
    }

    [Fact]
    public void Marking_as_not_returned_before_the_due_date_raises_no_event()
    {
        var loan = MakeLoan(Now.AddDays(3));

        Assert.True(loan.MarkNotReturned(Now).IsSuccess);

        Assert.Empty(loan.DomainEvents);
    }

    [Fact]
    public void Losing_the_item_before_the_due_date_raises_no_event()
    {
        var loan = MakeLoan(Now.AddDays(3));

        Assert.True(loan.MarkItemLost(Now).IsSuccess);

        Assert.Empty(loan.DomainEvents);
    }

    [Fact]
    public void Rehydrate_raises_no_event()
    {
        Assert.Empty(MakeLoan(Now.AddDays(-3)).DomainEvents);
    }

    private static Loan MakeLoan(DateTime dueDate, decimal lateFeePerDay = 1m) =>
        Loan.Rehydrate(
            new LoanId(10),
            Holder,
            checkoutDate: dueDate.AddDays(-7),
            dueDate,
            Item,
            LoanStatus.Active,
            returnedDate: null,
            fineAccrued: 0m,
            lateFeePerDay: lateFeePerDay,
            renewalCount: 0,
            communityId: 1);
}
