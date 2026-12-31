using TSQR.Common.Errors;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("555-0100")]
    [InlineData("+1 (555) 010-0100")]
    public void Create_AcceptsAValidNumber(string phone)
    {
        var result = PhoneNumber.Create(phone);

        Assert.True(result.IsSuccess);
        Assert.Equal(phone, result.Value.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("call me")]
    [InlineData("123")]
    [InlineData("12-34")]
    public void Create_RejectsAnInvalidNumber(string phone)
    {
        var result = PhoneNumber.Create(phone);

        Assert.True(result.IsFailure);
        Assert.Equal("phoneNumber", Assert.IsType<ValidationError>(result.Error).Code);
    }

    [Fact]
    public void Create_RejectsANumberOver50Characters()
    {
        var result = PhoneNumber.Create(new string('5', 51));

        Assert.True(result.IsFailure);
        Assert.IsType<ValidationError>(result.Error);
    }

    [Fact]
    public void Rehydrate_AcceptsAnyValue()
    {
        Assert.Equal("n/a", PhoneNumber.Rehydrate("n/a").Value);
    }

    [Fact]
    public void TwoNumbersWithTheSameValueAreEqual()
    {
        Assert.Equal(PhoneNumber.Create("555-0100").Value, PhoneNumber.Rehydrate("555-0100"));
    }
}
