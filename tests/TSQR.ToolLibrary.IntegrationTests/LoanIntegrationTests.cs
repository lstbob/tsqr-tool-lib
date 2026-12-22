using System.Net;
using System.Net.Http.Json;
using TSQR.Common.Authorization;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class LoanIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Loan_tool_stores_active_loan_for_linked_member()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 1);
        using var client = ClientFor(subject, Permissions.ToolsBorrow, Permissions.ToolsOperate);

        var response = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var loans = await Database.ScalarAsync<long>(
            "SELECT count(*) FROM Loans WHERE ItemId = @itemId AND MemberId = 1 AND Status = 1",
            ("itemId", itemId));
        Assert.Equal(1, loans);
    }

    [Fact]
    public async Task Return_ends_the_loan_and_the_member_can_loan_the_item_again()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 1);
        using var client = ClientFor(subject, Permissions.ToolsBorrow, Permissions.ToolsOperate);

        var first = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var returned = await client.PostAsJsonAsync("/api/tools/return", new { ItemId = itemId, ReturnedCondition = 2 });
        Assert.Equal(HttpStatusCode.OK, returned.StatusCode);
        var second = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        var returnedLoans = await Database.ScalarAsync<long>(
            "SELECT count(*) FROM Loans WHERE ItemId = @itemId AND MemberId = 1 AND Status = 2 AND FineAccrued = 0",
            ("itemId", itemId));
        var activeLoans = await Database.ScalarAsync<long>(
            "SELECT count(*) FROM Loans WHERE ItemId = @itemId AND MemberId = 1 AND Status = 1",
            ("itemId", itemId));
        Assert.Equal(1, returnedLoans);
        Assert.Equal(1, activeLoans);
    }

    [Fact]
    public async Task Mark_not_returned_stores_the_not_returned_status()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 1);
        using var client = ClientFor(subject, Permissions.ToolsBorrow, Permissions.ToolsOperate, Permissions.LoansManage);

        var loaned = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });
        Assert.Equal(HttpStatusCode.Created, loaned.StatusCode);
        var loanId = await Database.ScalarAsync<int>(
            "SELECT Id FROM Loans WHERE ItemId = @itemId AND MemberId = 1 AND Status = 1",
            ("itemId", itemId));

        var marked = await client.PostAsJsonAsync("/api/loans/mark-not-returned", new { LoanId = loanId });

        Assert.Equal(HttpStatusCode.OK, marked.StatusCode);
        var status = await Database.ScalarAsync<int>(
            "SELECT Status FROM Loans WHERE Id = @loanId",
            ("loanId", loanId));
        Assert.Equal(6, status);
    }

    [Fact]
    public async Task List_loans_returns_loaned_items_page()
    {
        var (toolId, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 1);
        using var operate = ClientFor(subject, Permissions.ToolsBorrow, Permissions.ToolsOperate);
        var loan = await operate.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });
        loan.EnsureSuccessStatusCode();

        using var client = ClientWith(Permissions.LoansManage);
        var page = await ReadJsonAsync(await client.GetAsync("/api/loans?page=1&pageSize=5"));
        var forTool = await ReadJsonAsync(await client.GetAsync($"/api/loans?toolId={toolId}&page=1&pageSize=5"));
        var expectedTotal = await Database.ScalarAsync<long>("SELECT count(*) FROM Loans WHERE Status = 1 AND CommunityId = 1");

        Assert.InRange(page.GetProperty("items").GetArrayLength(), 1, PageSize);
        Assert.True(page.GetProperty("totalCount").GetInt64() >= 1);
        Assert.Equal(expectedTotal, page.GetProperty("totalCount").GetInt64());
        Assert.Contains(itemId, forTool.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("itemId").GetInt32()));
    }

    [Fact]
    public async Task List_loans_exposes_the_loan_id_and_due_date()
    {
        var (toolId, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 1);
        using var operate = ClientFor(subject, Permissions.ToolsBorrow, Permissions.ToolsOperate);
        (await operate.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 })).EnsureSuccessStatusCode();
        var loanId = await Database.ScalarAsync<int>(
            "SELECT Id FROM Loans WHERE ItemId = @itemId AND Status = 1",
            ("itemId", itemId));

        using var client = ClientWith(Permissions.LoansManage);
        var page = await ReadJsonAsync(await client.GetAsync($"/api/loans?toolId={toolId}"));

        var first = page.GetProperty("items")[0];
        Assert.Equal(loanId, first.GetProperty("loanId").GetInt32());
        Assert.Equal(loanId, first.GetProperty("id").GetInt32());
        Assert.Equal(itemId, first.GetProperty("itemId").GetInt32());
        Assert.NotEqual(System.Text.Json.JsonValueKind.Null, first.GetProperty("dueDate").ValueKind);
    }
}
