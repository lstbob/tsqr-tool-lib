using System.Net;
using System.Net.Http.Json;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class ToolIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Register_tool_persists_tool_and_inventory_item()
    {
        var serial = UniqueSerial();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 1);
        using var client = ClientFor(subject, "tools.manage");

        var response = await client.PostAsJsonAsync("/api/tools/register", NewToolRequest(serial));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var toolId = ReadId(await ReadJsonAsync(response));
        Assert.True(toolId > 0);

        var toolRows = await Database.ScalarAsync<long>(
            "SELECT count(*) FROM Tools WHERE Id = @id AND ManufacturerId = 1",
            ("id", toolId));
        Assert.Equal(1, toolRows);

        var itemStatus = await Database.ScalarAsync<int>(
            "SELECT Status FROM InventoryItems WHERE SerialNumber = @serial AND ToolId = @toolId AND OriginalOwnerId = 1",
            ("serial", serial),
            ("toolId", toolId));
        Assert.Equal(1, itemStatus);
    }

    [Fact]
    public async Task List_tools_returns_one_page_and_total_count()
    {
        using var client = ClientWith();

        var first = await ReadJsonAsync(await client.GetAsync("/api/tools?page=1&pageSize=5"));
        var second = await ReadJsonAsync(await client.GetAsync("/api/tools?page=2&pageSize=5"));
        var expectedTotal = await Database.ScalarAsync<long>("SELECT count(*) FROM Tools WHERE CommunityId = 1");

        Assert.Equal(5, first.GetProperty("items").GetArrayLength());
        Assert.Equal(expectedTotal, first.GetProperty("totalCount").GetInt64());
        Assert.Empty(ItemIds(first).Intersect(ItemIds(second)));
        Assert.NotEmpty(ItemIds(second));
    }
}
