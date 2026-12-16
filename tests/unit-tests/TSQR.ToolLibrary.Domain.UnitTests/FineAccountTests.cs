using TSQR.ToolLibrary.Domain.Aggregates.LoanAggregate;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;
using TSQR.Common.Errors;
using TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class FineAccountTests
{
    private static readonly MemberId Holder = new(7);
    private static readonly DateTime At = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_returns_an_empty_account_with_a_zero_balance()
    {
        var result = FineAccount.Create(Holder, 1, "EUR");

        Assert.True(result.IsSuccess);
        Assert.Equal(Holder, result.Value.MemberId);
        Assert.Equal(1, result.Value.CommunityId);
        Assert.Equal("EUR", result.Value.Currency);
        Assert.Empty(result.Value.Entries);
        Assert.Equal(0m, result.Value.Balance.Amount);
        Assert.Equal("EUR", result.Value.Balance.Currency);
    }

    [Fact]
    public void Create_without_a_member_is_rejected()
    {
        var result = FineAccount.Create(null!, 1, "EUR");

        Assert.Equal("memberId", Assert.IsType<ValidationError>(result.Error).Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_without_a_community_is_rejected(int communityId)
    {
        var result = FineAccount.Create(Holder, communityId, "EUR");

        Assert.Equal("communityId", Assert.IsType<ValidationError>(result.Error).Code);
    }

    [Theory]
    [InlineData("eur")]
    [InlineData("EURO")]
    public void Create_with_an_invalid_currency_is_rejected(string currency)
    {
        var result = FineAccount.Create(Holder, 1, currency);

        Assert.Equal("currency", Assert.IsType<ValidationError>(result.Error).Code);
    }

    [Fact]
    public void Accrue_adds_an_Accrued_entry_and_raises_the_balance()
    {
        var account = NewAccount();

        var result = account.Accrue(new LoanId(11), Eur(7.50m), At);

        Assert.True(result.IsSuccess);
        var entry = Assert.Single(account.Entries);
        Assert.Equal(FineLedgerEntryKind.Accrued, entry.Kind);
        Assert.Equal(Eur(7.50m), entry.Amount);
        Assert.Equal(new LoanId(11), entry.LoanId);
        Assert.Equal(7.50m, account.Balance.Amount);
    }

    [Fact]
    public void A_loan_cannot_accrue_a_fine_twice()
    {
        var account = NewAccount();
        Assert.True(account.Accrue(new LoanId(11), Eur(4m), At).IsSuccess);

        var result = account.Accrue(new LoanId(11), Eur(4m), At);

        Assert.True(result.IsFailure);
        Assert.Equal("loanId", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Single(account.Entries);
        Assert.Equal(4m, account.Balance.Amount);
    }

    [Fact]
    public void Accrue_without_a_loan_is_rejected()
    {
        var result = NewAccount().Accrue(null!, Eur(4m), At);

        Assert.Equal("loanId", Assert.IsType<ValidationError>(result.Error).Code);
    }

    [Fact]
    public void Accrue_of_zero_is_rejected()
    {
        var account = NewAccount();

        var result = account.Accrue(new LoanId(11), Money.Zero("EUR"), At);

        Assert.Equal("amount", Assert.IsType<ValidationError>(result.Error).Code);
        Assert.Empty(account.Entries);
    }

    [Fact]
    public void Accrue_in_another_currency_is_rejected()
    {
        var account = NewAccount();

        var result = account.Accrue(new LoanId(11), Money.Create(4m, "USD").Value, At);

        Assert.Equal("currency", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Empty(account.Entries);
    }

    [Fact]
    public void The_balance_is_accrued_minus_paid_minus_waived()
    {
        var account = NewAccount();
        account.Accrue(new LoanId(1), Eur(30m), At);
        account.Accrue(new LoanId(2), Eur(20m), At);

        Assert.True(account.Pay(Eur(15m), new MemberId(99), At).IsSuccess);
        Assert.True(account.Waive(Eur(5m), "Tool was faulty", new MemberId(99), At).IsSuccess);

        Assert.Equal(30m, account.Balance.Amount);
        var paid = Assert.Single(account.Entries, e => e.Kind == FineLedgerEntryKind.Paid);
        Assert.Equal(Eur(15m), paid.Amount);
        var waived = Assert.Single(account.Entries, e => e.Kind == FineLedgerEntryKind.Waived);
        Assert.Equal(Eur(5m), waived.Amount);
        Assert.Equal("Tool was faulty", waived.Reason);
    }

    [Fact]
    public void Pay_lowers_the_balance_and_records_who_paid()
    {
        var account = AccountWithBalance(10m);

        var result = account.Pay(Eur(4m), new MemberId(99), At);

        Assert.True(result.IsSuccess);
        Assert.Equal(6m, account.Balance.Amount);
        var entry = account.Entries.Last();
        Assert.Equal(FineLedgerEntryKind.Paid, entry.Kind);
        Assert.Equal(new MemberId(99), entry.RecordedBy);
        Assert.Equal(At, entry.RecordedAt);
    }

    [Fact]
    public void Pay_of_the_full_balance_brings_it_to_zero()
    {
        var account = AccountWithBalance(10m);

        Assert.True(account.Pay(Eur(10m), null, At).IsSuccess);

        Assert.Equal(0m, account.Balance.Amount);
    }

    [Theory]
    [InlineData("0.00")]
    [InlineData("10.01")]
    public void An_invalid_payment_leaves_the_balance_unchanged(string amount)
    {
        var account = AccountWithBalance(10m);
        var money = Money.Create(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), "EUR").Value;

        var result = account.Pay(money, null, At);

        Assert.True(result.IsFailure);
        Assert.Equal(10m, account.Balance.Amount);
        Assert.Single(account.Entries);
    }

    [Fact]
    public void Pay_above_the_balance_is_a_domain_error_on_amount()
    {
        var result = AccountWithBalance(10m).Pay(Eur(10.01m), null, At);

        Assert.Equal("amount", Assert.IsType<DomainError>(result.Error).Code);
    }

    [Fact]
    public void Pay_of_zero_is_a_validation_error_on_amount()
    {
        var result = AccountWithBalance(10m).Pay(Money.Zero("EUR"), null, At);

        Assert.Equal("amount", Assert.IsType<ValidationError>(result.Error).Code);
    }

    [Fact]
    public void Pay_in_another_currency_is_rejected()
    {
        var account = AccountWithBalance(10m);

        var result = account.Pay(Money.Create(1m, "USD").Value, null, At);

        Assert.Equal("currency", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Equal(10m, account.Balance.Amount);
    }

    [Fact]
    public void Waive_lowers_the_balance_and_stores_the_trimmed_reason()
    {
        var account = AccountWithBalance(10m);

        var result = account.Waive(Eur(5m), "  Goodwill  ", new MemberId(99), At);

        Assert.True(result.IsSuccess);
        Assert.Equal(5m, account.Balance.Amount);
        var entry = account.Entries.Last();
        Assert.Equal(FineLedgerEntryKind.Waived, entry.Kind);
        Assert.Equal("Goodwill", entry.Reason);
    }

    [Fact]
    public void A_waiver_above_the_balance_is_rejected()
    {
        var account = AccountWithBalance(10m);

        var result = account.Waive(Eur(12m), "Goodwill", null, At);

        Assert.Equal("amount", Assert.IsType<DomainError>(result.Error).Code);
        Assert.Equal(10m, account.Balance.Amount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_waiver_without_a_reason_is_rejected(string? reason)
    {
        var account = AccountWithBalance(10m);

        var result = account.Waive(Eur(5m), reason!, null, At);

        Assert.Equal("reason", Assert.IsType<ValidationError>(result.Error).Code);
        Assert.Equal(10m, account.Balance.Amount);
    }

    [Fact]
    public void A_waiver_reason_of_501_characters_is_rejected()
    {
        var result = AccountWithBalance(10m).Waive(Eur(5m), new string('x', 501), null, At);

        Assert.Equal("reason", Assert.IsType<ValidationError>(result.Error).Code);
    }

    [Fact]
    public void A_waiver_reason_of_500_characters_is_accepted()
    {
        var result = AccountWithBalance(10m).Waive(Eur(5m), new string('x', 500), null, At);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Rehydrate_loads_the_entries_without_validation()
    {
        var entry = FineLedgerEntry.Rehydrate(
            new FineLedgerEntryId(3), FineLedgerEntryKind.Accrued, Eur(8m), new LoanId(5), null, null, At);

        var account = FineAccount.Rehydrate(new FineAccountId(2), Holder, 1, "EUR", [entry]);

        Assert.Equal(new FineAccountId(2), account.Id);
        Assert.Equal(8m, account.Balance.Amount);
        Assert.False(entry.IsNew);
    }

    private static Money Eur(decimal amount) => Money.Create(amount, "EUR").Value;

    private static FineAccount NewAccount() => FineAccount.Create(Holder, 1, "EUR").Value;

    private static FineAccount AccountWithBalance(decimal balance)
    {
        var account = NewAccount();
        Assert.True(account.Accrue(new LoanId(1), Eur(balance), At).IsSuccess);
        return account;
    }
}
