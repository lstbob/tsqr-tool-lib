using System.Net;
using System.Net.Http.Json;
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
        using var client = ClientFor(subject, "tools.operate");

        var response = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var loans = await Database.ScalarAsync<long>(
            "SELECT count(*) FROM Loans WHERE ItemId = @itemId AND MemberId = 1 AND Status = 1",
            ("itemId", itemId));
        Assert.Equal(1, loans);
    }

    [Fact]
    public async Task List_loans_returns_loaned_items_page()
    {
        var (toolId, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 1);
        using var operate = ClientFor(subject, "tools.operate");
        var loan = await operate.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });
        loan.EnsureSuccessStatusCode();

        using var client = ClientWith();
        var page = await ReadJsonAsync(await client.GetAsync("/api/loans?page=1&pageSize=5"));
        var forTool = await ReadJsonAsync(await client.GetAsync($"/api/loans?toolId={toolId}&page=1&pageSize=5"));
        var expectedTotal = await Database.ScalarAsync<long>("SELECT count(*) FROM InventoryItems WHERE Status = 3");

        Assert.InRange(page.GetProperty("items").GetArrayLength(), 1, PageSize);
        Assert.True(page.GetProperty("totalCount").GetInt64() >= 1);
        Assert.Equal(expectedTotal, page.GetProperty("totalCount").GetInt64());
        Assert.Contains(itemId, ItemIds(forTool));
    }
}
