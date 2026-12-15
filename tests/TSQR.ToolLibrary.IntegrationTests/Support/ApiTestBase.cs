using System.Net.Http.Json;
using System.Text.Json;

namespace TSQR.ToolLibrary.IntegrationTests.Support;

public abstract class ApiTestBase(ToolLibraryApiFixture fixture) : IDisposable
{
    protected const int PageSize = 5;

    internal ToolLibraryApiFactory Factory => fixture.Factory;

    internal TestDatabase Database => fixture.Database;

    public void Dispose() => Factory.WriteHook.Disarm();

    protected HttpClient ClientWith(params string[] permissions) =>
        Factory.CreateAuthorizedClient(TestTokens.Create(Guid.NewGuid(), permissions));

    protected HttpClient ClientFor(Guid subject, params string[] permissions) =>
        Factory.CreateAuthorizedClient(TestTokens.Create(subject, permissions));

    protected HttpClient ClientForCommunity(int communityId, Guid subject, params string[] permissions) =>
        Factory.CreateAuthorizedClient(TestTokens.Create(subject, permissions, communityId: communityId));

    protected HttpClient ClientWithoutCommunity(params string[] permissions) =>
        Factory.CreateAuthorizedClient(TestTokens.Create(Guid.NewGuid(), permissions, includeCommunity: false));

    protected async Task LinkMemberAsync(Guid subject, int memberId) =>
        await Database.ExecuteAsync(
            @"INSERT INTO MemberAccounts (MemberId, AuthSubject) VALUES (@memberId, @subject)
              ON CONFLICT (MemberId) DO UPDATE SET AuthSubject = EXCLUDED.AuthSubject",
            ("memberId", memberId),
            ("subject", subject));

    protected async Task<int> CreateMemberAsync(bool verified = true, int communityId = 1) =>
        await Database.ScalarAsync<int>(
            @"INSERT INTO Members (FirstName, MiddleName, LastName, Age, Address, Email, PhoneNumber, Status, IsVerified, CommunityId)
              VALUES ('Actor', 'Token', 'Tester', 30, '1 Test Street', @email, '555-0100', 1, @verified, @communityId) RETURNING Id",
            ("email", $"actor-{Guid.NewGuid():N}@example.test"),
            ("verified", verified),
            ("communityId", communityId));

    protected async Task<int> CreateLinkedMemberAsync(Guid subject, int communityId = 1)
    {
        var memberId = await CreateMemberAsync(communityId: communityId);
        await LinkMemberAsync(subject, memberId);
        return memberId;
    }

    protected static string UniqueSerial() => $"IT-{Guid.NewGuid():N}";

    protected static object NewToolRequest(string serialNumber, string? description = null) => new
    {
        Model = $"Integration model {serialNumber}",
        Description = description ?? "Integration test tool",
        ManufacturerId = 1,
        ToolType = 2,
        AmortizationRate = 2,
        SerialNumber = serialNumber,
        InitialCondition = 2,
    };

    protected async Task<(int ToolId, int ItemId, string SerialNumber)> CreateAvailableItemAsync(
        int communityId = 1,
        int manufacturerId = 1)
    {
        var serial = UniqueSerial();

        var toolId = await Database.ScalarAsync<int>(
            @"INSERT INTO Tools (Model, Description, ManufacturerId, ToolType, AmortizationRate, CommunityId)
              VALUES (@model, 'Integration test tool', @manufacturerId, 2, 2, @communityId) RETURNING Id",
            ("model", $"Integration model {serial}"),
            ("manufacturerId", manufacturerId),
            ("communityId", communityId));

        var itemId = await Database.ScalarAsync<int>(
            @"INSERT INTO InventoryItems (ToolId, OriginalOwnerId, InitialAcquisitionDate, SerialNumber, Status, Condition, CommunityId)
              VALUES (@toolId, 1, now(), @serial, 1, 2, @communityId) RETURNING Id",
            ("toolId", toolId),
            ("serial", serial),
            ("communityId", communityId));

        return (toolId, itemId, serial);
    }

    protected static int ReadId(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Number => element.GetInt32(),
        JsonValueKind.Object => element.EnumerateObject()
            .First(property => property.Name.Equals("value", StringComparison.OrdinalIgnoreCase))
            .Value.GetInt32(),
        _ => throw new InvalidOperationException($"Unexpected id payload: {element}"),
    };

    protected static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    protected static IReadOnlyList<int> ItemIds(JsonElement page) =>
        page.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetInt32())
            .ToList();

    protected async Task AssertPageAsync(string path, string countSql)
    {
        using var client = ClientWith();

        var response = await client.GetAsync($"{path}?page=1&pageSize={PageSize}");
        response.EnsureSuccessStatusCode();

        var page = await ReadJsonAsync(response);
        var expectedTotal = await Database.ScalarAsync<long>(countSql);

        Assert.InRange(page.GetProperty("items").GetArrayLength(), 1, PageSize);
        Assert.Equal(expectedTotal, page.GetProperty("totalCount").GetInt64());
    }
}
