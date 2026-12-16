namespace TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;

public sealed class FineLedgerEntry : Entity<FineLedgerEntryId>
{
    private FineLedgerEntry(
        FineLedgerEntryId id,
        FineLedgerEntryKind kind,
        Money amount,
        LoanId? loanId,
        string? reason,
        MemberId? recordedBy,
        DateTime recordedAt) : base(id)
    {
        Kind = kind;
        Amount = amount;
        LoanId = loanId;
        Reason = reason;
        RecordedBy = recordedBy;
        RecordedAt = recordedAt;
    }

    public FineLedgerEntryKind Kind { get; }

    public Money Amount { get; }

    public LoanId? LoanId { get; }

    public string? Reason { get; }

    public MemberId? RecordedBy { get; }

    public DateTime RecordedAt { get; }

    public bool IsNew => Id.Value == 0;

    internal static FineLedgerEntry Record(
        FineLedgerEntryKind kind,
        Money amount,
        LoanId? loanId,
        string? reason,
        MemberId? recordedBy,
        DateTime recordedAt) =>
        new(new FineLedgerEntryId(0), kind, amount, loanId, reason, recordedBy, recordedAt);

    public static FineLedgerEntry Rehydrate(
        FineLedgerEntryId id,
        FineLedgerEntryKind kind,
        Money amount,
        LoanId? loanId,
        string? reason,
        MemberId? recordedBy,
        DateTime recordedAt) =>
        new(id, kind, amount, loanId, reason, recordedBy, recordedAt);
}
