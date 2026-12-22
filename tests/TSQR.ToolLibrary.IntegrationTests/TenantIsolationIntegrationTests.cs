using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TSQR.Common.Authorization;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class TenantIsolationIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    private const int CommunityA = 1;
    private const int CommunityB = 2;

    private static readonly string[] AllPermissions =
    [
        Permissions.LoansManage,
        Permissions.MembersManage,
        Permissions.MembersRegister,
        Permissions.ToolsManage,
        Permissions.ToolsBorrow,
        Permissions.ToolsOperate,
        Permissions.ReservationsSelfService,
        Permissions.ReservationsComplete,
    ];

    [Fact]
    public async Task A_token_without_a_community_claim_cannot_read()
    {
        using var client = ClientWithoutCommunity();

        var response = await client.GetAsync("/api/tools");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_token_without_a_community_claim_cannot_write()
    {
        var email = $"nocommunity-{Guid.NewGuid():N}@example.test";
        using var client = ClientWithoutCommunity(Permissions.MembersRegister);

        var response = await client.PostAsJsonAsync("/api/members/register", RegisterMemberBody(email));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await Database.ScalarAsync<long>(
            "SELECT count(*) FROM Members WHERE Email = @email", ("email", email)));
    }

    [Fact]
    public async Task A_new_aggregate_gets_the_community_of_the_caller_register_member()
    {
        var email = $"communityb-{Guid.NewGuid():N}@example.test";
        using var client = ClientForCommunity(CommunityB, Guid.NewGuid(), Permissions.MembersRegister);

        var response = await client.PostAsJsonAsync("/api/members/register", RegisterMemberBody(email));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(CommunityB, await Database.ScalarAsync<int>(
            "SELECT CommunityId FROM Members WHERE Email = @email", ("email", email)));
    }

    [Fact]
    public async Task A_new_aggregate_gets_the_community_of_the_caller_register_tool()
    {
        var subject = Guid.NewGuid();
        await CreateLinkedMemberAsync(subject, CommunityB);
        var manufacturerId = await CreateManufacturerAsync(CommunityB);
        var serial = UniqueSerial();
        using var client = ClientForCommunity(CommunityB, subject, Permissions.ToolsManage);

        var response = await client.PostAsJsonAsync(
            "/api/tools/register",
            ToolRequest(serial, manufacturerId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var toolId = ReadId(await ReadJsonAsync(response));
        Assert.Equal(CommunityB, await Database.ScalarAsync<int>(
            "SELECT CommunityId FROM Tools WHERE Id = @id", ("id", toolId)));
        Assert.Equal(CommunityB, await Database.ScalarAsync<int>(
            "SELECT CommunityId FROM InventoryItems WHERE SerialNumber = @serial", ("serial", serial)));
    }

    [Fact]
    public async Task A_new_aggregate_gets_the_community_of_the_caller_reserve_tool()
    {
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject, CommunityB);
        var (_, itemId, _) = await CreateAvailableItemAsync(CommunityB);
        using var client = ClientForCommunity(CommunityB, subject, Permissions.ReservationsSelfService);

        var response = await client.PostAsJsonAsync(
            "/api/reservations/create",
            new { ItemId = itemId, MemberId = memberId, ReservationDate = DateTime.UtcNow.AddDays(1) });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(CommunityB, await Database.ScalarAsync<int>(
            "SELECT CommunityId FROM Reservations WHERE ItemId = @itemId AND MemberId = @memberId",
            ("itemId", itemId),
            ("memberId", memberId)));
    }

    [Fact]
    public async Task A_new_aggregate_gets_the_community_of_the_caller_loan_tool()
    {
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject, CommunityB);
        var (_, itemId, _) = await CreateAvailableItemAsync(CommunityB);
        using var client = ClientForCommunity(CommunityB, subject, Permissions.ToolsBorrow);

        var response = await client.PostAsJsonAsync(
            "/api/tools/loan",
            new { ItemId = itemId, MemberId = memberId });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(CommunityB, await Database.ScalarAsync<int>(
            "SELECT CommunityId FROM Loans WHERE ItemId = @itemId", ("itemId", itemId)));
    }

    [Fact]
    public async Task A_maintenance_record_keeps_the_community_of_its_inventory_item()
    {
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject, CommunityB);
        var (_, itemId, _) = await CreateAvailableItemAsync(CommunityB);
        using var client = ClientForCommunity(CommunityB, subject, Permissions.ToolsOperate);

        var response = await client.PostAsJsonAsync(
            "/api/tools/mark-for-repair",
            new { ItemId = itemId, ReportedById = memberId, Description = "Handle is cracked" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(CommunityB, await Database.ScalarAsync<int>(
            "SELECT CommunityId FROM MaintenanceRecords WHERE ItemId = @itemId", ("itemId", itemId)));
    }

    [Fact]
    public async Task A_user_is_resolved_only_to_a_member_of_the_callers_community()
    {
        var subject = Guid.NewGuid();
        await CreateLinkedMemberAsync(subject, CommunityA);
        var manufacturerId = await CreateManufacturerAsync(CommunityB);
        var serial = UniqueSerial();
        using var client = ClientForCommunity(CommunityB, subject, Permissions.ToolsManage);

        var response = await client.PostAsJsonAsync(
            "/api/tools/register",
            ToolRequest(serial, manufacturerId));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await Database.ScalarAsync<long>(
            "SELECT count(*) FROM InventoryItems WHERE SerialNumber = @serial", ("serial", serial)));
    }

    [Theory]
    [InlineData("/api/tools", "Tools")]
    [InlineData("/api/members", "Members")]
    [InlineData("/api/inventory", "InventoryItems")]
    [InlineData("/api/reservations", "Reservations")]
    [InlineData("/api/maintenance", "MaintenanceRecords")]
    public async Task Community_B_sees_none_of_the_rows_of_community_A_in_a_list(string path, string table)
    {
        await SeedCommunityAAsync();
        using var client = ClientForCommunity(CommunityB, Guid.NewGuid());

        var response = await client.GetAsync($"{path}?page=1&pageSize=100");

        response.EnsureSuccessStatusCode();
        var page = await ReadJsonAsync(response);
        var communityAIds = await IdsOfCommunityAAsync(table);
        Assert.NotEmpty(communityAIds);
        Assert.Empty(ItemIds(page).Intersect(communityAIds));
        Assert.Equal(
            await Database.ScalarAsync<long>($"SELECT count(*) FROM {table} WHERE CommunityId = @community", ("community", CommunityB)),
            page.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task Community_B_sees_none_of_the_rows_of_community_A_in_a_list_loans()
    {
        await SeedCommunityAAsync();
        using var client = ClientForCommunity(CommunityB, Guid.NewGuid(), Permissions.LoansManage);

        var response = await client.GetAsync("/api/loans?page=1&pageSize=100");

        response.EnsureSuccessStatusCode();
        var page = await ReadJsonAsync(response);
        var communityALoans = await Database.ColumnAsync<int>(
            "SELECT Id FROM Loans WHERE CommunityId = @community AND Status = 1", ("community", CommunityA));
        Assert.NotEmpty(communityALoans);
        var listed = page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("loanId").GetInt32()).ToList();
        Assert.Empty(listed.Intersect(communityALoans));
        Assert.Equal(
            await Database.ScalarAsync<long>(
                "SELECT count(*) FROM Loans WHERE CommunityId = @community AND Status = 1",
                ("community", CommunityB)),
            page.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task Community_B_sees_none_of_the_rows_of_community_A_in_a_list_manufacturers()
    {
        using var client = ClientForCommunity(CommunityB, Guid.NewGuid());

        var response = await client.GetAsync("/api/manufacturers");

        response.EnsureSuccessStatusCode();
        var manufacturers = await ReadJsonAsync(response);
        var communityAIds = await IdsOfCommunityAAsync("Manufacturers");
        Assert.NotEmpty(communityAIds);
        Assert.Empty(manufacturers.EnumerateArray().Select(m => m.GetProperty("id").GetInt32()).Intersect(communityAIds));
        Assert.Equal(
            await Database.ScalarAsync<long>("SELECT count(*) FROM Manufacturers WHERE CommunityId = @community", ("community", CommunityB)),
            manufacturers.GetArrayLength());
    }

    [Fact]
    public async Task The_dashboard_counts_only_the_community_of_the_caller()
    {
        await SeedCommunityAAsync();
        await CreateAvailableItemAsync(CommunityB);
        using var client = ClientForCommunity(CommunityB, Guid.NewGuid());

        var response = await client.GetAsync("/api/dashboard/stats");

        response.EnsureSuccessStatusCode();
        var stats = await ReadJsonAsync(response);
        Assert.Equal(await CountAsync("Tools"), stats.GetProperty("totalTools").GetInt32());
        Assert.Equal(await CountAsync("Members"), stats.GetProperty("totalMembers").GetInt32());
        Assert.Equal(await CountAsync("InventoryItems", "Status = 3"), stats.GetProperty("activeLoans").GetInt32());
        Assert.Equal(await CountAsync("InventoryItems", "IsUnderRepair = TRUE"), stats.GetProperty("underMaintenance").GetInt32());
        Assert.Equal(await CountAsync("Reservations", "Status = 1"), stats.GetProperty("pendingReservations").GetInt32());
    }

    [Theory]
    [InlineData("/api/tools/{0}", "Tools")]
    [InlineData("/api/members/{0}", "Members")]
    [InlineData("/api/inventory/{0}", "InventoryItems")]
    [InlineData("/api/reservations/{0}", "Reservations")]
    public async Task Community_B_cannot_read_a_row_of_community_A_by_id(string pathFormat, string table)
    {
        await SeedCommunityAAsync();
        var id = (await IdsOfCommunityAAsync(table)).First();
        using var client = ClientForCommunity(CommunityB, Guid.NewGuid());

        var response = await client.GetAsync(string.Format(pathFormat, id));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Community_B_cannot_change_a_row_of_community_A_over_HTTP_renew_loan()
    {
        var seed = await SeedCommunityAAsync();
        var dueBefore = await Database.ScalarAsync<DateTime>("SELECT DueDate FROM Loans WHERE Id = @id", ("id", seed.LoanId));
        var (client, callerMemberId) = await CommunityBCallerAsync();
        using var _ = client;

        var response = await client.PostAsync($"/api/loans/{seed.LoanId}/renew", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(dueBefore, await Database.ScalarAsync<DateTime>("SELECT DueDate FROM Loans WHERE Id = @id", ("id", seed.LoanId)));
        Assert.Equal(0, await Database.ScalarAsync<int>("SELECT RenewalCount FROM Loans WHERE Id = @id", ("id", seed.LoanId)));
    }

    [Fact]
    public async Task Community_B_cannot_change_a_row_of_community_A_over_HTTP_return_tool()
    {
        var seed = await SeedCommunityAAsync();
        var (client, callerMemberId) = await CommunityBCallerAsync();
        using var _ = client;

        var response = await client.PostAsJsonAsync("/api/tools/return", new { ItemId = seed.LoanedItemId, ReturnedCondition = 2 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(3, await Database.ScalarAsync<int>("SELECT Status FROM InventoryItems WHERE Id = @id", ("id", seed.LoanedItemId)));
        Assert.Equal(seed.MemberId, await Database.ScalarAsync<int>("SELECT CurrentHolderId FROM InventoryItems WHERE Id = @id", ("id", seed.LoanedItemId)));
    }

    [Fact]
    public async Task Community_B_cannot_change_a_row_of_community_A_over_HTTP_mark_tool_as_lost()
    {
        var seed = await SeedCommunityAAsync();
        var (client, callerMemberId) = await CommunityBCallerAsync();
        using var _ = client;

        var response = await client.PostAsJsonAsync(
            "/api/tools/mark-lost",
            new { ItemId = seed.AvailableItemId, ReporterId = callerMemberId });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(1, await Database.ScalarAsync<int>("SELECT Status FROM InventoryItems WHERE Id = @id", ("id", seed.AvailableItemId)));
    }

    [Fact]
    public async Task Community_B_cannot_change_a_row_of_community_A_over_HTTP_suspend_member()
    {
        var seed = await SeedCommunityAAsync();
        var statusBefore = await Database.ScalarAsync<int>("SELECT Status FROM Members WHERE Id = @id", ("id", seed.MemberId));
        var (client, callerMemberId) = await CommunityBCallerAsync();
        using var _ = client;

        var response = await client.PostAsJsonAsync("/api/members/suspend", new { MemberId = seed.MemberId });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(statusBefore, await Database.ScalarAsync<int>("SELECT Status FROM Members WHERE Id = @id", ("id", seed.MemberId)));
    }

    [Fact]
    public async Task Community_B_cannot_change_a_row_of_community_A_over_HTTP_cancel_reservation()
    {
        var seed = await SeedCommunityAAsync();
        var statusBefore = await Database.ScalarAsync<int>("SELECT Status FROM Reservations WHERE Id = @id", ("id", seed.ReservationId));
        var (client, callerMemberId) = await CommunityBCallerAsync();
        using var _ = client;

        var response = await client.PostAsJsonAsync("/api/reservations/cancel", new { ReservationId = seed.ReservationId });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(statusBefore, await Database.ScalarAsync<int>("SELECT Status FROM Reservations WHERE Id = @id", ("id", seed.ReservationId)));
    }

    private static object ToolRequest(string serialNumber, int manufacturerId) => new
    {
        Model = $"Tenant model {serialNumber}",
        Description = "Tenant isolation tool",
        ManufacturerId = manufacturerId,
        ToolType = 2,
        AmortizationRate = 2,
        SerialNumber = serialNumber,
        InitialCondition = 2,
    };

    private static object RegisterMemberBody(string email) => new
    {
        FirstName = "Ida",
        MiddleName = "Tenant",
        LastName = "Tester",
        Age = 30,
        Address = "1 Test Street, Testville",
        Email = email,
        PhoneNumber = "555-0199",
        Status = 1,
    };

    private async Task<(HttpClient Client, int MemberId)> CommunityBCallerAsync()
    {
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject, CommunityB);
        return (ClientForCommunity(CommunityB, subject, AllPermissions), memberId);
    }

    private async Task<int> CreateManufacturerAsync(int communityId) =>
        await Database.ScalarAsync<int>(
            "INSERT INTO Manufacturers (Name, CommunityId) VALUES (@name, @communityId) RETURNING Id",
            ("name", $"Maker {Guid.NewGuid():N}"),
            ("communityId", communityId));

    private async Task<int> CountAsync(string table, string? filter = null) =>
        (int)await Database.ScalarAsync<long>(
            $"SELECT count(*) FROM {table} WHERE CommunityId = @community" + (filter is null ? string.Empty : $" AND {filter}"),
            ("community", CommunityB));

    private async Task<IReadOnlyList<int>> IdsOfCommunityAAsync(string table) =>
        await Database.ColumnAsync<int>($"SELECT Id FROM {table} WHERE CommunityId = @community", ("community", CommunityA));

    private async Task<CommunityASeed> SeedCommunityAAsync()
    {
        var memberId = await CreateMemberAsync(communityId: CommunityA);
        var (_, loanedItemId, _) = await CreateAvailableItemAsync(CommunityA);
        await Database.ExecuteAsync(
            "UPDATE InventoryItems SET Status = 3, CurrentHolderId = @memberId, LastBorrowedDate = now() WHERE Id = @itemId",
            ("memberId", memberId),
            ("itemId", loanedItemId));
        var loanId = await Database.ScalarAsync<int>(
            @"INSERT INTO Loans (MemberId, CheckoutDate, DueDate, ItemId, Status, CommunityId)
              VALUES (@memberId, now() - interval '2 days', now() + interval '3 days', @itemId, 1, @community) RETURNING Id",
            ("memberId", memberId),
            ("itemId", loanedItemId),
            ("community", CommunityA));

        var (_, availableItemId, _) = await CreateAvailableItemAsync(CommunityA);
        var reservationId = await Database.ScalarAsync<int>(
            @"INSERT INTO Reservations (ItemId, MemberId, ReservationDate, ExpiryDate, Status, IsConfirmed, QueuePosition, CommunityId)
              VALUES (@itemId, @memberId, now(), now() + interval '14 days', 1, FALSE, 1, @community) RETURNING Id",
            ("itemId", availableItemId),
            ("memberId", memberId),
            ("community", CommunityA));

        var (_, repairItemId, _) = await CreateAvailableItemAsync(CommunityA);
        await Database.ExecuteAsync(
            "UPDATE InventoryItems SET IsUnderRepair = TRUE WHERE Id = @itemId",
            ("itemId", repairItemId));
        await Database.ExecuteAsync(
            @"INSERT INTO MaintenanceRecords (ItemId, ReportedById, ReportedDate, Description, Status, CommunityId)
              VALUES (@itemId, @memberId, now(), 'Community A repair', 1, @community)",
            ("itemId", repairItemId),
            ("memberId", memberId),
            ("community", CommunityA));

        return new CommunityASeed(memberId, loanedItemId, loanId, availableItemId, reservationId);
    }

    private sealed record CommunityASeed(
        int MemberId,
        int LoanedItemId,
        int LoanId,
        int AvailableItemId,
        int ReservationId);
}
