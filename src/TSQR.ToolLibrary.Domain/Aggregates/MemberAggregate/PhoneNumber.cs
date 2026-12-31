namespace TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

public sealed class PhoneNumber : ValueObject
{
    public const int MaxLength = 50;
    public const int MinDigits = 5;

    private PhoneNumber(string value) => Value = value;

    public string Value { get; }

    public static Result<PhoneNumber> Create(string phoneNumber)
    {
        var trimmed = phoneNumber?.Trim() ?? "";
        if (trimmed.Length == 0)
            return new ValidationError("phoneNumber", "Phone number is required.");
        if (trimmed.Length > MaxLength)
            return new ValidationError("phoneNumber", $"Phone number must be {MaxLength} characters or fewer.");
        if (!trimmed.All(c => char.IsAsciiDigit(c) || " +-().".Contains(c))
            || trimmed.Count(char.IsAsciiDigit) < MinDigits)
            return new ValidationError("phoneNumber", "Phone number is not a valid phone number.");

        return new PhoneNumber(trimmed);
    }

    public static PhoneNumber Rehydrate(string phoneNumber) => new(phoneNumber);

    public override string ToString() => Value;

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }
}
