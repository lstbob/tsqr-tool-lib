using System.Net;
using System.Net.Http.Json;
using TSQR.Common.Authorization;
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
    public async Task Loan_without_tools_borrow_returns_403()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 1);
        using var client = ClientFor(subject, Permissions.ToolsOperate, Permissions.ReservationsSelfService);

        var response = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertNoLoanAsync(itemId);
    }

    [Fact]
    public async Task Loan_for_self_with_only_tools_borrow_returns_200()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 2);
        using var client = ClientFor(subject, Permissions.ToolsBorrow);

        var response = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 2 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, await Database.ScalarAsync<long>(
            "SELECT count(*) FROM Loans WHERE ItemId = @itemId AND MemberId = 2 AND Status = 1",
            ("itemId", itemId)));
    }

    [Fact]
    public async Task Loan_for_other_member_with_only_tools_borrow_returns_403()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 2);
        using var client = ClientFor(subject, Permissions.ToolsBorrow);

        var response = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertNoLoanAsync(itemId);
    }

    [Fact]
    public async Task Loan_for_other_member_with_tools_borrow_and_tools_operate_returns_200()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 2);
        using var client = ClientFor(subject, Permissions.ToolsBorrow, Permissions.ToolsOperate);

        var response = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, await Database.ScalarAsync<long>(
            "SELECT count(*) FROM Loans WHERE ItemId = @itemId AND MemberId = 1 AND Status = 1",
            ("itemId", itemId)));
    }

    [Fact]
    public async Task Loan_for_other_member_with_members_manage_but_no_tools_operate_returns_403()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 2);
        using var client = ClientFor(subject, Permissions.ToolsBorrow, Permissions.MembersManage);

        var response = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertNoLoanAsync(itemId);
    }

    private async Task AssertNoLoanAsync(int itemId) =>
        Assert.Equal(0, await Database.ScalarAsync<long>(
            "SELECT count(*) FROM Loans WHERE ItemId = @itemId",
            ("itemId", itemId)));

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
