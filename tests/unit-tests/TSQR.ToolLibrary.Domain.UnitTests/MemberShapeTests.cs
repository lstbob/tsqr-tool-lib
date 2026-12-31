using TSQR.Common.Errors;
using TSQR.ToolLibrary.Domain.Aggregates.MemberAggregate;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class MemberShapeTests
{
    [Fact]
    public void The_member_aggregate_has_no_name_age_or_address()
    {
        var names = typeof(Member).GetProperties().Select(p => p.Name).ToHashSet();

        foreach (var removed in new[] { "FirstName", "MiddleName", "LastName", "Age", "Address", "TypedFullName" })
            Assert.DoesNotContain(removed, names);

        Assert.Equal(typeof(EmailAddress), typeof(Member).GetProperty("Email")!.PropertyType);
        Assert.Equal(typeof(PhoneNumber), typeof(Member).GetProperty("PhoneNumber")!.PropertyType);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("a@@example.com")]
    [InlineData("a b@example.com")]
    [InlineData("a@example")]
    public void An_invalid_email_address_is_a_ValidationError(string email)
    {
        var result = Member.Create(email, "555-0100", MemberStatus.Active, communityId: 1);

        Assert.True(result.IsFailure);
        Assert.Equal("email", Assert.IsType<ValidationError>(result.Error).Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("call me")]
    [InlineData("123")]
    public void An_invalid_phone_number_is_a_ValidationError(string phone)
    {
        var result = Member.Create("ada@example.com", phone, MemberStatus.Active, communityId: 1);

        Assert.True(result.IsFailure);
        Assert.Equal("phoneNumber", Assert.IsType<ValidationError>(result.Error).Code);
    }

    [Fact]
    public void A_valid_member_is_created_with_email_and_phone_value_objects()
    {
        var result = Member.Create("ada@example.com", "555-0100", MemberStatus.Active, communityId: 1);

        Assert.True(result.IsSuccess);
        Assert.Equal("ada@example.com", result.Value.Email.Value);
        Assert.Equal("555-0100", result.Value.PhoneNumber.Value);
    }

    [Fact]
    public void A_stored_member_with_an_invalid_email_and_phone_still_loads()
    {
        var member = Member.Create(
            new MemberId(3), "old-address", "n/a", MemberStatus.Active,
            isVerified: true, verifiedByAdminId: new MemberId(1), verificationDate: DateTime.UtcNow, communityId: 1);

        Assert.Equal("old-address", member.Email.Value);
        Assert.Equal("n/a", member.PhoneNumber.Value);
    }
}
