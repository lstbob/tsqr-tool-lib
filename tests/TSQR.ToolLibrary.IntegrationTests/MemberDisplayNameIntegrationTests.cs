using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TSQR.ToolLibrary.Application.IntegrationEvents.Inbound;
using TSQR.ToolLibrary.Application.Member.Names;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Postgres;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class MemberDisplayNameIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    private static readonly string[] Staff = ["members.manage", "members.register", "tools.manage", "tools.operate", "loans.manage"];

    [Fact]
    public async Task Registration_writes_the_typed_name_and_the_member_shows_it()
    {
        using var client = ClientWith(Staff);

        var id = await RegisterAsync(client, "Grace", "Brewster", "Hopper");

        Assert.Equal("Grace Brewster Hopper",
            await Database.ScalarAsync<string>("SELECT FullName FROM MemberNames WHERE MemberId = @id", ("id", id)));
        var detail = await ReadJsonAsync(await client.GetAsync($"/api/members/{id}"));
        Assert.Equal("Grace Brewster Hopper", detail.GetProperty("fullName").GetString());
        foreach (var removed in new[] { "firstName", "middleName", "lastName", "age", "address" })
            Assert.False(detail.TryGetProperty(removed, out _), $"The member detail still has {removed}.");
    }

    [Fact]
    public async Task A_registered_member_stores_its_typed_name_only_in_MemberNames_and_the_old_columns_hold_their_defaults()
    {
        using var client = ClientWith(Staff);

        var id = await RegisterAsync(client, "Ada", "", "Lovelace");

        Assert.Equal("Ada Lovelace",
            await Database.ScalarAsync<string>("SELECT FullName FROM MemberNames WHERE MemberId = @id", ("id", id)));
        foreach (var column in new[] { "FirstName", "MiddleName", "LastName", "Address" })
            Assert.Equal("", await Database.ScalarAsync<string>($"SELECT {column} FROM Members WHERE Id = @id", ("id", id)));
        Assert.Equal(0, await Database.ScalarAsync<int>("SELECT Age FROM Members WHERE Id = @id", ("id", id)));
    }

    [Fact]
    public async Task Registration_without_a_last_name_writes_no_Members_row_and_no_MemberNames_row()
    {
        using var client = ClientWith(Staff);
        var email = $"names-{Guid.NewGuid():N}@example.test";

        var response = await client.PostAsJsonAsync("/api/members/register", new
        {
            FirstName = "Ada",
            MiddleName = "",
            LastName = "",
            Email = email,
            PhoneNumber = "555-0100",
            Status = 1,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await Database.ScalarAsync<int>("SELECT count(*) FROM Members WHERE Email = @email", ("email", email)));
    }

    [Theory]
    [InlineData("not-an-email", "555-0100")]
    [InlineData("ada@example.test", "call me")]
    public async Task Registration_with_an_invalid_email_or_phone_is_rejected_and_writes_nothing(string email, string phone)
    {
        using var client = ClientWith(Staff);
        var marker = Marker();
        var sent = email.Contains('@') ? $"{marker}{email}" : email;

        var response = await client.PostAsJsonAsync("/api/members/register", new
        {
            FirstName = marker,
            MiddleName = "",
            LastName = "Tester",
            Email = sent,
            PhoneNumber = phone,
            Status = 1,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await Database.ScalarAsync<int>(
            "SELECT count(*) FROM MemberNames WHERE FullName LIKE @name", ("name", marker + "%")));
    }

    [Fact]
    public async Task An_update_of_an_old_member_leaves_the_five_old_columns_unchanged()
    {
        using var client = ClientWith(Staff);
        var id = await Database.ScalarAsync<int>(
            @"INSERT INTO Members (FirstName, MiddleName, LastName, Age, Address, Email, PhoneNumber, Status, IsVerified, CommunityId)
              VALUES ('Old', 'Mid', 'Name', 30, '1 Test Street', @email, '555-0100', 1, TRUE, 1) RETURNING Id",
            ("email", $"old-{Guid.NewGuid():N}@example.test"));

        var response = await client.PostAsJsonAsync("/api/members/suspend", new { MemberId = id });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, await Database.ScalarAsync<int>("SELECT Status FROM Members WHERE Id = @id", ("id", id)));
        Assert.Equal("Old", await Database.ScalarAsync<string>("SELECT FirstName FROM Members WHERE Id = @id", ("id", id)));
        Assert.Equal("Mid", await Database.ScalarAsync<string>("SELECT MiddleName FROM Members WHERE Id = @id", ("id", id)));
        Assert.Equal("Name", await Database.ScalarAsync<string>("SELECT LastName FROM Members WHERE Id = @id", ("id", id)));
        Assert.Equal(30, await Database.ScalarAsync<int>("SELECT Age FROM Members WHERE Id = @id", ("id", id)));
        Assert.Equal("1 Test Street", await Database.ScalarAsync<string>("SELECT Address FROM Members WHERE Id = @id", ("id", id)));
    }

    [Fact]
    public async Task The_identity_name_wins_over_the_typed_name_in_the_member_list()
    {
        using var client = ClientWith(Staff);
        var marker = Marker();
        var id = await RegisterAsync(client, marker, "", "Typed");
        var user = Guid.NewGuid();
        await LinkMemberAsync(user, id);
        await SetUserNameAsync(user, $"{marker} Identity", 1);

        var page = await ReadJsonAsync(await client.GetAsync($"/api/members?search={marker}"));

        var names = page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("fullName").GetString()).ToList();
        Assert.Equal([$"{marker} Identity"], names);
    }

    [Fact]
    public void The_host_does_not_start_without_a_name_writer()
    {
        using var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.RemoveAll<IMemberNameWriter>()));

        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }

    [Fact]
    public async Task A_member_with_a_linked_account_shows_the_account_name_in_every_list()
    {
        using var client = ClientWith(Staff);
        var marker = Marker();
        var member = await CreateNamedMemberAsync("Ada", "Lovelace");
        await Database.ExecuteAsync("INSERT INTO MemberNames (MemberId, FullName) VALUES (@id, 'Ada Lovelace')", ("id", member));
        var user = Guid.NewGuid();
        await LinkMemberAsync(user, member);
        await SetUserNameAsync(user, $"Ada King {marker}", 1);

        var (reservation, loan, item, maintenance) = await CreateActivityAsync(member);

        await AssertEveryListAsync(client, member, reservation, loan, item, maintenance, $"Ada King {marker}");
    }

    [Fact]
    public async Task A_newer_name_change_updates_the_name_in_the_lists()
    {
        using var client = ClientWith(Staff);
        var marker = Marker();
        var member = await CreateNamedMemberAsync("Ada", "Lovelace");
        var user = Guid.NewGuid();
        await LinkMemberAsync(user, member);
        await SetUserNameAsync(user, $"Ada Lovelace {marker}", 1);

        using (var uow = new DapperUnitOfWork(new PostgresConnectionFactory(UserNameStoreIntegrationTests.ConnectionString)))
        {
            await new UserNameChangedHandler(new DapperUserNameStore(uow))
                .HandleAsync(new UserNameChanged(user, $"Ada King {marker}", 2), CancellationToken.None);
            await uow.SaveChangesAsync();
        }

        var page = await ReadJsonAsync(await client.GetAsync($"/api/members?search={marker}"));
        Assert.Contains(page.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("fullName").GetString() == $"Ada King {marker}");
    }

    [Fact]
    public async Task A_member_with_a_typed_name_and_no_account_shows_the_typed_name()
    {
        using var client = ClientWith(Staff);
        var marker = Marker();
        var member = await CreateNamedMemberAsync("Ada", "Lovelace");
        await Database.ExecuteAsync(
            "INSERT INTO MemberNames (MemberId, FullName) VALUES (@id, @name)", ("id", member), ("name", $"Typed {marker}"));
        var (reservation, loan, item, maintenance) = await CreateActivityAsync(member);

        await AssertEveryListAsync(client, member, reservation, loan, item, maintenance, $"Typed {marker}");
    }

    [Fact]
    public async Task A_member_registered_before_this_change_shows_the_Members_name()
    {
        using var client = ClientWith(Staff);
        var member = await CreateNamedMemberAsync("Alan", "Turing", middle: "Mathison");
        var (reservation, loan, item, maintenance) = await CreateActivityAsync(member);

        await AssertEveryListAsync(client, member, reservation, loan, item, maintenance, "Alan Mathison Turing");
    }

    [Fact]
    public async Task Search_and_sort_use_the_display_name()
    {
        using var client = ClientWith(Staff);
        var marker = Marker();
        var zoe = await CreateNamedMemberAsync("Zed", "Zzz");
        var ada = await CreateNamedMemberAsync("Aaa", "Aaa");
        var bob = await CreateNamedMemberAsync("Bbb", "Bbb");
        await SetTypedNameAsync(zoe, $"{marker} Zoe Adams");
        await SetTypedNameAsync(ada, $"{marker} Ada King");
        await SetTypedNameAsync(bob, $"{marker} Bob Young");

        var searched = await ReadJsonAsync(await client.GetAsync($"/api/members?search={marker.ToUpperInvariant()}+ada+KING"));
        var names = searched.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("fullName").GetString()).ToList();
        Assert.Equal([$"{marker} Ada King"], names);
        Assert.Equal(1, searched.GetProperty("totalCount").GetInt32());

        var all = await ReadJsonAsync(await client.GetAsync($"/api/members?search={marker}"));
        Assert.Equal(
            [$"{marker} Ada King", $"{marker} Bob Young", $"{marker} Zoe Adams"],
            all.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("fullName").GetString()).ToList());
    }

    [Fact]
    public async Task Search_still_matches_the_email()
    {
        using var client = ClientWith(Staff);
        var member = await CreateNamedMemberAsync("Eve", "Mail");
        var email = await Database.ScalarAsync<string>("SELECT Email FROM Members WHERE Id = @id", ("id", member));

        var page = await ReadJsonAsync(await client.GetAsync($"/api/members?search={email!.ToUpperInvariant()}"));

        Assert.Contains(page.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetInt32() == member);
    }

    [Fact]
    public async Task Another_tenants_members_never_appear()
    {
        var marker = Marker();
        var other = await CreateMemberAsync(communityId: 2);
        await SetTypedNameAsync(other, $"Other {marker}");
        using var client = ClientWith(Staff);

        var page = await ReadJsonAsync(await client.GetAsync($"/api/members?search={marker}"));

        Assert.Empty(page.GetProperty("items").EnumerateArray());
    }

    private async Task AssertEveryListAsync(
        HttpClient client, int member, int reservation, int loan, int item, int maintenance, string expected)
    {
        var members = await ReadJsonAsync(await client.GetAsync($"/api/members/{member}"));
        Assert.Equal(expected, members.GetProperty("fullName").GetString());

        var reservationDetail = await ReadJsonAsync(await client.GetAsync($"/api/reservations/{reservation}"));
        Assert.Equal(expected, reservationDetail.GetProperty("memberName").GetString());

        var loanDetail = await ReadJsonAsync(await client.GetAsync($"/api/loans/{loan}"));
        Assert.Equal(expected, loanDetail.GetProperty("memberName").GetString());

        var inventory = await ReadJsonAsync(await client.GetAsync($"/api/inventory/{item}"));
        Assert.Equal(expected, inventory.GetProperty("originalOwnerName").GetString());
        Assert.Equal(expected, inventory.GetProperty("currentHolderName").GetString());

        var maintenanceList = await ReadJsonAsync(await client.GetAsync("/api/maintenance?page=1&pageSize=100"));
        var record = maintenanceList.GetProperty("items").EnumerateArray().Single(r => r.GetProperty("id").GetInt32() == maintenance);
        Assert.Equal(expected, record.GetProperty("reportedByName").GetString());
        Assert.Equal(expected, record.GetProperty("completedByName").GetString());
    }

    private async Task<(int Reservation, int Loan, int Item, int Maintenance)> CreateActivityAsync(int member)
    {
        var (_, reservedItem, _) = await CreateAvailableItemAsync();
        var reservation = await Database.ScalarAsync<int>(
            @"INSERT INTO Reservations (ItemId, MemberId, ReservationDate, ExpiryDate, Status, IsConfirmed, QueuePosition, CommunityId)
              VALUES (@item, @member, now(), now() + interval '14 days', 1, FALSE, 1, 1) RETURNING Id",
            ("item", reservedItem), ("member", member));

        var (_, heldItem, _) = await CreateAvailableItemAsync();
        await Database.ExecuteAsync("UPDATE InventoryItems SET OriginalOwnerId = @member, CurrentHolderId = @member WHERE Id = @item", ("member", member), ("item", heldItem));
        var loan = await Database.ScalarAsync<int>(
            @"INSERT INTO Loans (MemberId, CheckoutDate, DueDate, ItemId, Status, CommunityId)
              VALUES (@member, now(), now() + interval '7 days', @item, 1, 1) RETURNING Id",
            ("member", member), ("item", heldItem));

        var (_, repairItem, _) = await CreateAvailableItemAsync();
        var maintenance = await Database.ScalarAsync<int>(
            @"INSERT INTO MaintenanceRecords (ItemId, ReportedById, ReportedDate, Description, Status, CompletedById, CompletedDate, CommunityId)
              VALUES (@item, @member, now(), 'Cracked', 3, @member, now(), 1) RETURNING Id",
            ("item", repairItem), ("member", member));

        return (reservation, loan, heldItem, maintenance);
    }

    private async Task<int> RegisterAsync(HttpClient client, string first, string middle, string last)
    {
        var response = await client.PostAsJsonAsync("/api/members/register", new
        {
            FirstName = first,
            MiddleName = middle,
            LastName = last,
            Email = $"names-{Guid.NewGuid():N}@example.test",
            PhoneNumber = "555-0100",
            Status = 1,
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ReadId(await ReadJsonAsync(response));
    }

    private Task<int> CreateNamedMemberAsync(string first, string last, string middle = "") =>
        Database.ScalarAsync<int>(
            @"INSERT INTO Members (FirstName, MiddleName, LastName, Age, Address, Email, PhoneNumber, Status, IsVerified, CommunityId)
              VALUES (@first, @middle, @last, 30, '1 Test Street', @email, '555-0100', 1, TRUE, 1) RETURNING Id",
            ("first", first), ("middle", middle), ("last", last), ("email", $"names-{Guid.NewGuid():N}@example.test"));

    private Task SetTypedNameAsync(int member, string name) =>
        Database.ExecuteAsync(
            @"INSERT INTO MemberNames (MemberId, FullName) VALUES (@id, @name)
              ON CONFLICT (MemberId) DO UPDATE SET FullName = EXCLUDED.FullName",
            ("id", member), ("name", name));

    private Task SetUserNameAsync(Guid user, string name, int version) =>
        Database.ExecuteAsync(
            @"INSERT INTO UserNames (UserId, FullName, NameVersion) VALUES (@id, @name, @version)
              ON CONFLICT (UserId) DO UPDATE SET FullName = EXCLUDED.FullName, NameVersion = EXCLUDED.NameVersion",
            ("id", user), ("name", name), ("version", version));

    private static string Marker() => $"zq{Guid.NewGuid():N}"[..14];
}
