using System.Net;
using System.Net.Http.Json;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class ConcurrencyIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Update_details_with_stale_row_version_returns_409()
    {
        var (toolId, _, serial) = await CreateAvailableItemAsync();
        using var client = ClientWith("tools.manage");
        var original = await Database.ScalarAsync<string>(
            "SELECT Description FROM Tools WHERE Id = @id",
            ("id", toolId));

        Factory.WriteHook.Arm();
        var response = await client.PostAsJsonAsync(
            "/api/tools/update-details",
            new
            {
                ToolId = toolId,
                Model = $"Integration model {serial}",
                Description = "Changed by the stale request",
                ManufacturerId = 1,
                ToolType = 2,
                AmortizationRate = 2,
            });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await ReadJsonAsync(response);
        Assert.Equal(409, problem.GetProperty("status").GetInt32());
        Assert.Equal("Concurrency conflict", problem.GetProperty("title").GetString());
        var stored = await Database.ScalarAsync<string>(
            "SELECT Description FROM Tools WHERE Id = @id",
            ("id", toolId));
        Assert.Equal(original, stored);
    }
}
