using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class MemberCreateOptionalAddressTests
{
    [Fact]
    public void Create_WithAnEmptyAddress_SucceedsAndStoresAnEmptyAddress()
    {
        var result = Member.Create("Ada", "", "Lovelace", 0, "", "a@example.com", "555-0100", MemberStatus.Active, null, 1);

        Assert.True(result.IsSuccess);
        Assert.Equal("", result.Value.Address);
        Assert.Equal(0, result.Value.Age);
    }

    [Theory]
    [InlineData("", "Lovelace", "a@example.com", "555-0100")]
    [InlineData("Ada", "", "a@example.com", "555-0100")]
    [InlineData("Ada", "Lovelace", "", "555-0100")]
    [InlineData("Ada", "Lovelace", "a@example.com", "")]
    public void Create_StillRejectsAnEmptyRequiredField(string first, string last, string email, string phone)
    {
        var result = Member.Create(first, "", last, 30, "", email, phone, MemberStatus.Active, null, 1);

        Assert.True(result.IsFailure);
    }
}
