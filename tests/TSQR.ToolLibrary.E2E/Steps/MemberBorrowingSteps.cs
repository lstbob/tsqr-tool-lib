using System.Text.Json;
using Reqnroll;
using TSQR.ToolLibrary.E2E.Support;

namespace TSQR.ToolLibrary.E2E.Steps;

[Binding]
public sealed class MemberBorrowingSteps(ToolLibraryApi api)
{
    [Given("member {int} is verified")]
    public async Task GivenMemberIsVerified(int memberId)
    {
        await api.SendAsync(HttpMethod.Get, $"/api/members/{memberId}", null);
        Assert.Equal(200, api.StatusCode);
        if (JsonValues.TryResolve(api.ParseBody(), "isVerified", out var verified)
            && verified.ValueKind == JsonValueKind.True)
            return;

        await api.SendAsync(
            HttpMethod.Post,
            "/api/members/verify",
            JsonSerializer.Serialize(new { memberId, adminId = 1 }));
        Assert.Equal(200, api.StatusCode);
    }
}
