using System.Net;
using System.Net.Http.Json;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class MaintenanceIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Mark_for_repair_stores_open_maintenance_record()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 1);
        using var client = ClientFor(subject, "tools.operate");

        var response = await client.PostAsJsonAsync(
            "/api/tools/mark-for-repair",
            new { ItemId = itemId, ReportedById = 1, Description = "Handle is cracked" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var status = await Database.ScalarAsync<int?>(
            "SELECT Status FROM MaintenanceRecords WHERE ItemId = @itemId AND ReportedById = 1 AND CompletedDate IS NULL",
            ("itemId", itemId));
        Assert.Contains(status, new int?[] { 1, 2 });
    }

    [Fact]
    public Task List_maintenance_returns_one_page_and_total_count() =>
        AssertPageAsync("/api/maintenance", "SELECT count(*) FROM MaintenanceRecords WHERE CommunityId = 1");
}
