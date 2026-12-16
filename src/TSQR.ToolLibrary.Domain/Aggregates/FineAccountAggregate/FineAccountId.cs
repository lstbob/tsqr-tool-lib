namespace TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;

public class FineAccountId(int value) : ValueObject, IIntegerId
{
    public int Value { get; } = value;

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }
}
