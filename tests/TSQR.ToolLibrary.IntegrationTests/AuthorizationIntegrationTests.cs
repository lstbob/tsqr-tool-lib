using System.Net;
using System.Net.Http.Json;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class AuthorizationIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Missing_permission_returns_403()
    {
        var serial = UniqueSerial();
        using var client = ClientWith("reservations.self-service");

        var response = await client.PostAsJsonAsync("/api/tools/register", NewToolRequest(serial));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var tools = await Database.ScalarAsync<long>(
            "SELECT count(*) FROM Tools WHERE Model = @model",
            ("model", $"Integration model {serial}"));
        Assert.Equal(0, tools);
    }

    [Fact]
    public async Task Loan_for_other_member_without_members_manage_returns_403()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 2);
        using var client = ClientFor(subject, "tools.operate");

        var response = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var loans = await Database.ScalarAsync<long>(
            "SELECT count(*) FROM Loans WHERE ItemId = @itemId",
            ("itemId", itemId));
        Assert.Equal(0, loans);
    }

    [Theory]
    [InlineData("no-token")]
    [InlineData("unknown-signing-key")]
    public async Task Missing_or_foreign_signed_token_returns_401(string scenario)
    {
        using var client = scenario == "no-token"
            ? Factory.CreateClient()
            : Factory.CreateAuthorizedClient(
                TestTokens.CreateWithOtherKey(Guid.NewGuid(), ["tools.manage", "members.manage"]));

        var response = await client.GetAsync("/api/members?page=1&pageSize=5");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
