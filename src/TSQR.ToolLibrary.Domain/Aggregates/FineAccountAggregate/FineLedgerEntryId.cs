namespace TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;

public class FineLedgerEntryId(int value) : ValueObject, IIntegerId
{
    public int Value { get; } = value;

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }
}
