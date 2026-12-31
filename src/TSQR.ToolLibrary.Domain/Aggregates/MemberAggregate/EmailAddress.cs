namespace TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

public sealed class EmailAddress : ValueObject
{
    public const int MaxLength = 200;

    private EmailAddress(string value) => Value = value;

    public string Value { get; }

    public static Result<EmailAddress> Create(string email)
    {
        var trimmed = email?.Trim() ?? "";
        if (trimmed.Length == 0)
            return new ValidationError("email", "Email is required.");
        if (trimmed.Length > MaxLength)
            return new ValidationError("email", $"Email must be {MaxLength} characters or fewer.");
        if (!IsWellFormed(trimmed))
            return new ValidationError("email", "Email is not a valid email address.");

        return new EmailAddress(trimmed);
    }

    public static EmailAddress Rehydrate(string email) => new(email);

    private static bool IsWellFormed(string value)
    {
        if (value.Any(char.IsWhiteSpace))
            return false;

        var parts = value.Split('@');
        if (parts.Length != 2 || parts[0].Length == 0)
            return false;

        var labels = parts[1].Split('.');
        return labels.Length >= 2 && labels.All(label => label.Length > 0);
    }

    public override string ToString() => Value;

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }
}
