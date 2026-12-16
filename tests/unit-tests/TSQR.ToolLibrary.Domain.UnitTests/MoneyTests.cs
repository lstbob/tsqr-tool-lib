using TSQR.Common.Errors;
using TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class MoneyTests
{
    [Fact]
    public void Default_currency_is_EUR() => Assert.Equal("EUR", Money.DefaultCurrency);

    [Fact]
    public void A_fine_amount_is_money_in_a_currency()
    {
        var result = Money.Create(7.50m, "EUR");

        Assert.True(result.IsSuccess);
        Assert.Equal(7.50m, result.Value.Amount);
        Assert.Equal("EUR", result.Value.Currency);
        Assert.Equal("7.50 EUR", result.Value.ToString());
    }

    [Fact]
    public void Zero_is_allowed_and_reports_IsZero()
    {
        var money = Money.Create(0m, "EUR");

        Assert.True(money.IsSuccess);
        Assert.True(money.Value.IsZero);
        Assert.True(Money.Zero("EUR").IsZero);
    }

    [Theory]
    [InlineData("-1.00", "EUR", "amount")]
    [InlineData("1.005", "EUR", "amount")]
    [InlineData("1.00", "eur", "currency")]
    [InlineData("1.00", "EURO", "currency")]
    [InlineData("1.00", "EU", "currency")]
    [InlineData("1.00", "", "currency")]
    [InlineData("1.00", null, "currency")]
    public void Invalid_money_is_rejected(string amount, string? currency, string field)
    {
        var result = Money.Create(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), currency!);

        Assert.True(result.IsFailure);
        var error = Assert.IsType<ValidationError>(result.Error);
        Assert.Equal(field, error.Code);
    }

    [Fact]
    public void Money_in_different_currencies_cannot_be_added()
    {
        var eur = Money.Create(5.00m, "EUR").Value;
        var usd = Money.Create(5.00m, "USD").Value;

        var result = eur.Add(usd);

        Assert.True(result.IsFailure);
        var error = Assert.IsType<DomainError>(result.Error);
        Assert.Equal("currency", error.Code);
    }

    [Fact]
    public void Money_in_different_currencies_cannot_be_subtracted()
    {
        var result = Money.Create(5m, "EUR").Value.Subtract(Money.Create(1m, "USD").Value);

        Assert.True(result.IsFailure);
        Assert.Equal("currency", Assert.IsType<DomainError>(result.Error).Code);
    }

    [Fact]
    public void Add_sums_amounts_in_the_same_currency()
    {
        var result = Money.Create(5.25m, "EUR").Value.Add(Money.Create(1.50m, "EUR").Value);

        Assert.True(result.IsSuccess);
        Assert.Equal(6.75m, result.Value.Amount);
    }

    [Fact]
    public void Subtract_below_zero_is_rejected()
    {
        var result = Money.Create(1m, "EUR").Value.Subtract(Money.Create(2m, "EUR").Value);

        Assert.True(result.IsFailure);
        Assert.Equal("amount", Assert.IsType<DomainError>(result.Error).Code);
    }

    [Fact]
    public void Subtract_lowers_the_amount()
    {
        var result = Money.Create(5m, "EUR").Value.Subtract(Money.Create(2m, "EUR").Value);

        Assert.True(result.IsSuccess);
        Assert.Equal(3m, result.Value.Amount);
    }

    [Fact]
    public void Money_with_the_same_amount_and_currency_is_equal()
    {
        var a = Money.Create(7.5m, "EUR").Value;
        var b = Money.Create(7.50m, "EUR").Value;

        Assert.Equal(a, b);
        Assert.NotEqual(a, Money.Create(7.5m, "USD").Value);
    }
}
