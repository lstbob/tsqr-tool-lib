using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class MemberTypedFullNameTests
{
    [Fact]
    public void TypedFullName_JoinsFirstMiddleAndLastWithOneSpace()
    {
        var member = Create("Grace", "Brewster", "Hopper");

        Assert.Equal("Grace Brewster Hopper", member.TypedFullName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void TypedFullName_SkipsAnEmptyOrWhitespaceMiddleName(string middle)
    {
        var member = Create("Alan", middle, "Turing");

        Assert.Equal("Alan Turing", member.TypedFullName);
    }

    [Fact]
    public void TypedFullName_TrimsEachPart()
    {
        var member = Create("  Ada ", " Marie ", " Lovelace  ");

        Assert.Equal("Ada Marie Lovelace", member.TypedFullName);
    }

    private static Member Create(string first, string middle, string last) =>
        Member.Create(first, middle, last, 30, "1 Main St", "m@example.com", "555-0100", MemberStatus.Active, null, 1).Value;
}
