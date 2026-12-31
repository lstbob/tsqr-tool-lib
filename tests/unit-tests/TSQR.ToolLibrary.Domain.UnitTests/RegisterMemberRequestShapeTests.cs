using TSQR.ToolLibrary.WebApi.Controllers.Dtos;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class RegisterMemberRequestShapeTests
{
    [Fact]
    public void The_register_request_has_no_age_and_no_address()
    {
        var names = typeof(RegisterMemberRequest).GetProperties().Select(p => p.Name).ToHashSet();

        Assert.DoesNotContain("Age", names);
        Assert.DoesNotContain("Address", names);
        foreach (var kept in new[] { "FirstName", "MiddleName", "LastName", "Email", "PhoneNumber", "Status", "MembershipStartDate", "MembershipType" })
            Assert.Contains(kept, names);
    }

    [Fact]
    public void A_request_with_first_name_last_name_email_phone_and_status_is_valid()
    {
        var request = new RegisterMemberRequest("Ada", "", "Lovelace", Email: "a@example.com", PhoneNumber: "555-0100", Status: 1);

        Assert.Equal("Ada", request.FirstName);
        Assert.Equal("Lovelace", request.LastName);
        Assert.Equal("a@example.com", request.Email);
        Assert.Equal("555-0100", request.PhoneNumber);
        Assert.Equal(1, request.Status);
    }
}
