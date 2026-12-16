namespace TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;

public sealed class FineAccount : Entity<FineAccountId>, IAggregateRoot
{
    private readonly List<FineLedgerEntry> entries = [];

    private FineAccount(FineAccountId id, MemberId memberId, int communityId, string currency) : base(id)
    {
        MemberId = memberId;
        CommunityId = communityId;
        Currency = currency;
    }

    public MemberId MemberId { get; }

    public int CommunityId { get; }

    public string Currency { get; }

    public IReadOnlyList<FineLedgerEntry> Entries => entries;

    public Money Balance
    {
        get
        {
            var balance = entries.Sum(e => e.Kind == FineLedgerEntryKind.Accrued ? e.Amount.Amount : -e.Amount.Amount);
            return Money.Create(balance, Currency).Value;
        }
    }

    public static Result<FineAccount> Create(MemberId memberId, int communityId, string currency)
    {
        if (memberId is null)
            return new ValidationError("memberId", "Member ID is required.");

        if (communityId <= 0)
            return new ValidationError("communityId", "Community ID is required.");

        var currencyResult = Money.Create(0m, currency);
        if (currencyResult.IsFailure)
            return currencyResult.Error;

        return new FineAccount(new FineAccountId(0), memberId, communityId, currency);
    }

    public static FineAccount Rehydrate(
        FineAccountId id,
        MemberId memberId,
        int communityId,
        string currency,
        IEnumerable<FineLedgerEntry> entries)
    {
        var account = new FineAccount(id, memberId, communityId, currency);
        account.entries.AddRange(entries);
        return account;
    }

    public Result Accrue(LoanId loanId, Money amount, DateTime recordedAt)
    {
        if (loanId is null)
            return new ValidationError("loanId", "Loan ID is required.");

        var amountResult = CheckAmount(amount);
        if (amountResult.IsFailure)
            return amountResult.Error;

        if (entries.Any(e => e.Kind == FineLedgerEntryKind.Accrued && loanId.Equals(e.LoanId)))
            return new DomainError("loanId", "A fine for this loan is already recorded.");

        entries.Add(FineLedgerEntry.Record(FineLedgerEntryKind.Accrued, amount, loanId, null, null, recordedAt));
        return Result.Success();
    }

    public Result Pay(Money amount, MemberId? recordedBy, DateTime recordedAt)
    {
        var check = CheckSettlement(amount, "Payment exceeds the outstanding balance.");
        if (check.IsFailure)
            return check.Error;

        entries.Add(FineLedgerEntry.Record(FineLedgerEntryKind.Paid, amount, null, null, recordedBy, recordedAt));
        return Result.Success();
    }

    public Result Waive(Money amount, string reason, MemberId? recordedBy, DateTime recordedAt)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return new ValidationError("reason", "A reason is required to waive a fine.");

        if (reason.Trim().Length > 500)
            return new ValidationError("reason", "Reason must be 500 characters or fewer.");

        var check = CheckSettlement(amount, "Waiver exceeds the outstanding balance.");
        if (check.IsFailure)
            return check.Error;

        entries.Add(FineLedgerEntry.Record(FineLedgerEntryKind.Waived, amount, null, reason.Trim(), recordedBy, recordedAt));
        return Result.Success();
    }

    private Result CheckAmount(Money amount)
    {
        if (amount.Amount <= 0)
            return new ValidationError("amount", "Amount must be greater than zero.");

        if (amount.Currency != Currency)
            return new DomainError("currency", "Currency does not match the fine account.");

        return Result.Success();
    }

    private Result CheckSettlement(Money amount, string excessMessage)
    {
        var amountResult = CheckAmount(amount);
        if (amountResult.IsFailure)
            return amountResult.Error;

        if (amount.Amount > Balance.Amount)
            return new DomainError("amount", excessMessage);

        return Result.Success();
    }
}
