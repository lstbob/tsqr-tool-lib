using TSQR.Common.Errors;
using TSQR.ToolLibrary.Domain.Aggregates.InventoryAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.ToolLibrary.Domain.Events;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class LoanReturnReminderTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Lead = TimeSpan.FromDays(1);

    [Fact]
    public void An_active_loan_inside_the_reminder_window_gets_a_return_reminder()
    {
        var due = Utc("2026-12-21T09:00:00Z");
        var loan = Make(LoanStatus.Active, due);

        var result = loan.RemindReturn(Now, Lead);

        Assert.True(result.IsSuccess);
        Assert.Equal(Now, loan.ReturnReminderSentAt);
        var raised = Assert.IsType<ReturnReminderEvent>(Assert.Single(loan.DomainEvents));
        Assert.Equal(loan.Id, raised.LoanId);
        Assert.Equal(loan.ItemId, raised.ItemId);
        Assert.Equal(loan.MemberId, raised.BorrowerId);
        Assert.Equal(due, raised.DueDate);
        Assert.Equal(loan.CommunityId, raised.CommunityId);
        Assert.Equal(LoanStatus.Active, loan.Status);
    }

    [Theory]
    [InlineData("2026-12-21T10:00:00Z")]
    [InlineData("2026-12-20T10:00:01Z")]
    public void The_window_boundaries_that_are_inside_get_a_return_reminder(string due)
    {
        var loan = Make(LoanStatus.Active, Utc(due));

        Assert.True(loan.RemindReturn(Now, Lead).IsSuccess);
        Assert.Equal(Now, loan.ReturnReminderSentAt);
    }

    [Fact]
    public void A_return_reminder_is_not_sent_twice()
    {
        var loan = Make(LoanStatus.Active, Utc("2026-12-21T09:00:00Z"));
        Assert.True(loan.RemindReturn(Now, Lead).IsSuccess);
        loan.ClearDomainEvents();

        var result = loan.RemindReturn(Now.AddMinutes(1), Lead);

        Assert.True(result.IsFailure);
        Assert.Equal("ReturnReminderSentAt", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Empty(loan.DomainEvents);
    }

    [Fact]
    public void A_rehydrated_loan_with_a_sent_reminder_is_not_reminded_again()
    {
        var loan = Make(
            LoanStatus.Active, Utc("2026-12-21T09:00:00Z"), returnReminderSentAt: Now.AddHours(-1));

        var result = loan.RemindReturn(Now, Lead);

        Assert.True(result.IsFailure);
        Assert.Equal("ReturnReminderSentAt", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Empty(loan.DomainEvents);
        Assert.Equal(Now.AddHours(-1), loan.ReturnReminderSentAt);
    }

    [Theory]
    [InlineData("2026-12-21T10:00:01Z")]
    [InlineData("2026-12-20T10:00:00Z")]
    [InlineData("2026-12-18T10:00:00Z")]
    public void A_return_reminder_outside_the_window_is_refused(string due)
    {
        var loan = Make(LoanStatus.Active, Utc(due));

        var result = loan.RemindReturn(Now, Lead);

        Assert.True(result.IsFailure);
        Assert.Equal("DueDate", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Empty(loan.DomainEvents);
        Assert.Null(loan.ReturnReminderSentAt);
    }

    [Theory]
    [InlineData(LoanStatus.Returned)]
    [InlineData(LoanStatus.Overdue)]
    [InlineData(LoanStatus.Lost)]
    [InlineData(LoanStatus.NotReturned)]
    public void A_loan_that_is_not_active_gets_no_return_reminder(LoanStatus status)
    {
        var loan = Make(status, Utc("2026-12-21T09:00:00Z"));

        var result = loan.RemindReturn(Now, Lead);

        Assert.True(result.IsFailure);
        Assert.Equal("Status", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Empty(loan.DomainEvents);
        Assert.Null(loan.ReturnReminderSentAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_zero_or_negative_lead_time_is_a_validation_error(int days)
    {
        var loan = Make(LoanStatus.Active, Utc("2026-12-21T09:00:00Z"));

        var result = loan.RemindReturn(Now, TimeSpan.FromDays(days));

        Assert.True(result.IsFailure);
        Assert.IsType<ValidationError>(result.Error);
        Assert.Empty(loan.DomainEvents);
        Assert.Null(loan.ReturnReminderSentAt);
    }

    private static DateTime Utc(string value) =>
        DateTime.Parse(value, null, System.Globalization.DateTimeStyles.AdjustToUniversal);

    private static Loan Make(LoanStatus status, DateTime due, DateTime? returnReminderSentAt = null) =>
        Loan.Rehydrate(
            new LoanId(1), new MemberId(3), due.AddDays(-7), due, new InventoryItemId(2), status,
            returnedDate: null, fineAccrued: 0m, lateFeePerDay: 1m, renewalCount: 0, communityId: 1,
            returnReminderSentAt: returnReminderSentAt);
}
