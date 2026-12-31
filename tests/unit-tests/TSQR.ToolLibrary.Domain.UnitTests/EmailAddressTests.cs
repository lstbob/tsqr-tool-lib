using TSQR.Common.Errors;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class EmailAddressTests
{
    [Theory]
    [InlineData("ada@example.com")]
    [InlineData("  ada.l@mail.example.org  ")]
    public void Create_AcceptsAValidAddressAndTrimsIt(string email)
    {
        var result = EmailAddress.Create(email);

        Assert.True(result.IsSuccess);
        Assert.Equal(email.Trim(), result.Value.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("a@@example.com")]
    [InlineData("a b@example.com")]
    [InlineData("a@example")]
    [InlineData("@example.com")]
    [InlineData("a@.com")]
    public void Create_RejectsAnInvalidAddress(string email)
    {
        var result = EmailAddress.Create(email);

        Assert.True(result.IsFailure);
        Assert.Equal("email", Assert.IsType<ValidationError>(result.Error).Code);
    }

    [Fact]
    public void Create_RejectsAnAddressOver200Characters()
    {
        var result = EmailAddress.Create(new string('a', 195) + "@x.com");

        Assert.True(result.IsFailure);
        Assert.IsType<ValidationError>(result.Error);
    }

    [Fact]
    public void Rehydrate_AcceptsAnyValue()
    {
        Assert.Equal("old-address", EmailAddress.Rehydrate("old-address").Value);
    }

    [Fact]
    public void TwoAddressesWithTheSameValueAreEqual()
    {
        Assert.Equal(EmailAddress.Create("a@example.com").Value, EmailAddress.Rehydrate("a@example.com"));
    }
}
