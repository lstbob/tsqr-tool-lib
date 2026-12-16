using System.Globalization;
using System.Text.RegularExpressions;

namespace TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;

/// <summary>An amount of money in one ISO 4217 currency.</summary>
public sealed class Money : ValueObject
{
    public const string DefaultCurrency = "EUR";

    private static readonly Regex CurrencyPattern = new("^[A-Z]{3}$", RegexOptions.Compiled);

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    public string Currency { get; }

    public bool IsZero => Amount == 0m;

    public static Result<Money> Create(decimal amount, string currency)
    {
        if (currency is null || !CurrencyPattern.IsMatch(currency))
            return new ValidationError("currency", "Currency must be a three-letter ISO 4217 code.");

        if (amount < 0)
            return new ValidationError("amount", "Amount cannot be negative.");

        if (decimal.Round(amount, 2) != amount)
            return new ValidationError("amount", "Amount must have at most two decimal places.");

        return new Money(amount, currency);
    }

    public static Money Zero(string currency) => Create(0m, currency).Value;

    public Result<Money> Add(Money other)
    {
        if (other.Currency != Currency)
            return new DomainError("currency", "Currency does not match.");

        return Create(Amount + other.Amount, Currency);
    }

    public Result<Money> Subtract(Money other)
    {
        if (other.Currency != Currency)
            return new DomainError("currency", "Currency does not match.");

        if (Amount - other.Amount < 0)
            return new DomainError("amount", "Amount cannot be negative.");

        return Create(Amount - other.Amount, Currency);
    }

    public override string ToString() => $"{Amount.ToString("F2", CultureInfo.InvariantCulture)} {Currency}";

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }
}
