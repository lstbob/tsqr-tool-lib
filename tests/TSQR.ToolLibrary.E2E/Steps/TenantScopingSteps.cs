using System.Globalization;
using System.Text.Json;
using Reqnroll;
using TSQR.ToolLibrary.E2E.Support;

namespace TSQR.ToolLibrary.E2E.Steps;

[Binding]
public sealed class TenantScopingSteps(
    ScenarioState state,
    ToolLibraryApi api,
    ToolLibraryState tool,
    ApiSteps apiSteps,
    ToolLibrarySteps toolSteps)
{
    private const int PageSize = 100;

    private int memberId;
    private int reservationId;
    private int loanId;
    private string? registeredEmail;
    private string? snapshotPath;
    private string? snapshotBody;

    [Given("community 1 has a member, a tool and an inventory item")]
    public async Task GivenCommunity1HasAMemberAToolAndAnInventoryItem()
    {
        await AsAdminAsync(async () =>
        {
            await toolSteps.GivenAToolIsRegisteredWithOneInventoryItem();
            await api.SendAsync(HttpMethod.Post, "/api/members/register", MemberBody($"c1-{Guid.NewGuid():N}@example.test"));
            Assert.True(api.StatusCode == 200, $"Registering the member failed with status {api.StatusCode}.");
            memberId = JsonValues.ReadId(api.ParseBody());
            await api.SendAsync(HttpMethod.Post, "/api/members/verify", JsonSerializer.Serialize(new { memberId, adminId = 1 }));
            Assert.True(api.StatusCode == 200, $"Verifying the member failed with status {api.StatusCode}.");
        });
    }

    [Given("community 2 has a member and no tool")]
    public async Task GivenCommunity2HasAMemberAndNoTool()
    {
        await SignInAsync(E2EConfig.Community2Email, E2EConfig.Community2Password);
        await api.SendAsync(HttpMethod.Get, "/api/tools?page=1&pageSize=1", null);
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "totalCount", out var tools));
        Assert.Equal(0, tools.GetInt32());

        await api.SendAsync(HttpMethod.Get, "/api/members?page=1&pageSize=1", null);
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "totalCount", out var members));
        Assert.True(members.GetInt32() >= 1, "Community 2 has no member.");
        state.AccessToken = null;
    }

    [Given("the caller has a valid token without the community_id claim")]
    public Task GivenTheCallerHasATokenWithoutTheCommunityClaim() =>
        SignInAsync(E2EConfig.NoCommunityEmail, E2EConfig.NoCommunityPassword);

    [Given("the caller belongs to community 2")]
    public Task GivenTheCallerBelongsToCommunity2() =>
        SignInAsync(E2EConfig.Community2Email, E2EConfig.Community2Password);

    [When("the caller requests the list of tools")]
    public Task WhenTheCallerRequestsTheListOfTools() => api.SendAsync(HttpMethod.Get, "/api/tools", null);

    [When("the caller registers a member")]
    public Task WhenTheCallerRegistersAMember()
    {
        registeredEmail = $"nocommunity-{Guid.NewGuid():N}@example.test";
        return api.SendAsync(HttpMethod.Post, "/api/members/register", MemberBody(registeredEmail));
    }

    [When("the caller requests the list of {string}")]
    public Task WhenTheCallerRequestsTheListOf(string resource) =>
        api.SendAsync(HttpMethod.Get, ListPath(resource), null);

    [When("the caller requests the dashboard statistics")]
    public Task WhenTheCallerRequestsTheDashboardStatistics() =>
        api.SendAsync(HttpMethod.Get, "/api/dashboard/stats", null);

    [When("the caller requests the {string} of community 1 by id")]
    public async Task WhenTheCallerRequestsTheResourceOfCommunity1ById(string resource)
    {
        var token = state.AccessToken;
        string path = resource switch
        {
            "tool" => $"/api/tools/{tool.ToolId}",
            "member" => $"/api/members/{memberId}",
            "inventory item" => $"/api/inventory/{tool.ItemId}",
            "reservation" => $"/api/reservations/{await AsAdminAsync(ReserveAsync)}",
            _ => throw new ArgumentException($"Unknown resource \"{resource}\"."),
        };
        state.AccessToken = token;
        await api.SendAsync(HttpMethod.Get, path, null);
    }

    [When("the caller sends the {string} request for a row of community 1")]
    public async Task WhenTheCallerSendsTheRequestForARowOfCommunity1(string command)
    {
        var token = state.AccessToken;
        var callerMemberId = await ReadCallerMemberIdAsync();
        var (method, path, body) = await AsAdminAsync(async () =>
        {
            var request = await PrepareAsync(command, callerMemberId);
            await SnapshotAsync();
            return request;
        });
        state.AccessToken = token;
        await api.SendAsync(method, path, body);
    }

    [Then("no member row is written")]
    public async Task ThenNoMemberRowIsWritten()
    {
        Assert.NotNull(registeredEmail);
        await AsAdminAsync(async () =>
        {
            await api.SendAsync(HttpMethod.Get, $"/api/members?search={Uri.EscapeDataString(registeredEmail)}", null);
            Assert.Equal(200, api.StatusCode);
            Assert.True(JsonValues.TryResolve(api.ParseBody(), "totalCount", out var total));
            Assert.Equal(0, total.GetInt32());
        });
    }

    [Then("the list holds no row of community 1")]
    public async Task ThenTheListHoldsNoRowOfCommunity1()
    {
        var communityTwo = Items(api.ParseBody()).Select(IdOf).ToHashSet();
        var path = lastListPath ?? throw new InvalidOperationException("No list was requested.");
        var communityOne = await AsAdminAsync(async () =>
        {
            await api.SendAsync(HttpMethod.Get, path, null);
            Assert.Equal(200, api.StatusCode);
            return Items(api.ParseBody()).Select(IdOf).ToHashSet();
        });

        Assert.Empty(communityTwo.Intersect(communityOne));
    }

    [Then("the total count does not count a row of community 1")]
    public async Task ThenTheTotalCountDoesNotCountARowOfCommunity1()
    {
        var path = lastListPath ?? throw new InvalidOperationException("No list was requested.");
        await api.SendAsync(HttpMethod.Get, path, null);
        Assert.Equal(200, api.StatusCode);
        var body = api.ParseBody();
        var communityTwo = Items(body).Select(IdOf).ToList();
        var distinct = communityTwo.ToHashSet();
        Assert.Equal(communityTwo.Count, distinct.Count);

        if (body.ValueKind == JsonValueKind.Object)
        {
            Assert.True(body.TryGetProperty("totalCount", out var total), "The list has no totalCount.");
            Assert.True(distinct.Count < PageSize, "The page is full, so the count cannot be compared.");
            Assert.Equal(distinct.Count, total.GetInt32());
        }

        var communityOne = await AsAdminAsync(async () =>
        {
            await api.SendAsync(HttpMethod.Get, path, null);
            Assert.Equal(200, api.StatusCode);
            return Items(api.ParseBody()).Select(IdOf).ToHashSet();
        });

        Assert.Empty(distinct.Intersect(communityOne));
    }

    [Then("the figures count no tool, member, item or reservation of community 1")]
    public async Task ThenTheFiguresCountNoRowOfCommunity1()
    {
        var stats = api.ParseBody().Clone();
        Assert.Equal(await TotalAsync("/api/tools"), stats.GetProperty("totalTools").GetInt32());
        Assert.Equal(await TotalAsync("/api/members"), stats.GetProperty("totalMembers").GetInt32());
        Assert.Equal(await TotalAsync("/api/loans"), stats.GetProperty("activeLoans").GetInt32());
        Assert.Equal(await TotalAsync("/api/reservations?status=1"), stats.GetProperty("pendingReservations").GetInt32());
    }

    [Then("the row of community 1 is unchanged")]
    public async Task ThenTheRowOfCommunity1IsUnchanged()
    {
        Assert.NotNull(snapshotPath);
        var after = await AsAdminAsync(async () =>
        {
            await api.SendAsync(HttpMethod.Get, snapshotPath, null);
            Assert.Equal(200, api.StatusCode);
            return api.ParseBodyText();
        });

        Assert.Equal(snapshotBody, after);
    }

    private string? lastListPath;

    private string ListPath(string resource)
    {
        var path = resource switch
        {
            "tools" => "/api/tools",
            "members" => "/api/members",
            "inventory items" => "/api/inventory",
            "loans" => "/api/loans",
            "reservations" => "/api/reservations",
            "maintenance records" => "/api/maintenance",
            "manufacturers" => "/api/manufacturers",
            _ => throw new ArgumentException($"Unknown resource \"{resource}\"."),
        };
        lastListPath = resource == "manufacturers" ? path : $"{path}?page=1&pageSize={PageSize}";
        return lastListPath;
    }

    private async Task<(HttpMethod Method, string Path, string? Body)> PrepareAsync(string command, int callerMemberId)
    {
        switch (command)
        {
            case "renew loan":
                await LoanAsync();
                snapshotPath = $"/api/loans?toolId={tool.ToolId}";
                return (HttpMethod.Post, $"/api/loans/{loanId}/renew", null);
            case "return tool":
                await LoanAsync();
                snapshotPath = $"/api/inventory/{tool.ItemId}";
                return (HttpMethod.Post, "/api/tools/return", JsonSerializer.Serialize(new { itemId = tool.ItemId, returnedCondition = 2 }));
            case "mark tool as lost":
                snapshotPath = $"/api/inventory/{tool.ItemId}";
                return (HttpMethod.Post, "/api/tools/mark-lost", JsonSerializer.Serialize(new { itemId = tool.ItemId, reporterId = callerMemberId }));
            case "suspend member":
                snapshotPath = $"/api/members/{memberId}";
                return (HttpMethod.Post, "/api/members/suspend", JsonSerializer.Serialize(new { memberId }));
            case "cancel reservation":
                await ReserveAsync();
                snapshotPath = $"/api/reservations/{reservationId}";
                return (HttpMethod.Post, "/api/reservations/cancel", JsonSerializer.Serialize(new { reservationId }));
            default:
                throw new ArgumentException($"Unknown command \"{command}\".");
        }
    }

    private async Task SnapshotAsync()
    {
        Assert.NotNull(snapshotPath);
        await api.SendAsync(HttpMethod.Get, snapshotPath, null);
        Assert.Equal(200, api.StatusCode);
        snapshotBody = api.ParseBodyText();
    }

    private async Task LoanAsync()
    {
        await api.SendAsync(
            HttpMethod.Post,
            "/api/tools/loan",
            JsonSerializer.Serialize(new { itemId = tool.ItemId, memberId }));
        Assert.True(api.StatusCode == 200, $"Loaning the item failed with status {api.StatusCode}.");
        await api.SendAsync(HttpMethod.Get, $"/api/loans?toolId={tool.ToolId}", null);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "items.0.loanId", out var id));
        loanId = JsonValues.ReadId(id);
    }

    private async Task<int> ReserveAsync()
    {
        await api.SendAsync(
            HttpMethod.Post,
            "/api/reservations/create",
            JsonSerializer.Serialize(new
            {
                itemId = tool.ItemId,
                memberId,
                reservationDate = DateTime.UtcNow.AddDays(1).ToString("o", CultureInfo.InvariantCulture),
            }));
        Assert.True(api.StatusCode == 200, $"Reserving the item failed with status {api.StatusCode}.");
        reservationId = JsonValues.ReadId(api.ParseBody());
        return reservationId;
    }

    private async Task<int> ReadCallerMemberIdAsync()
    {
        await api.SendAsync(HttpMethod.Get, "/api/members?page=1&pageSize=1", null);
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "items.0.id", out var id), "Community 2 has no member.");
        return id.GetInt32();
    }

    private async Task<int> TotalAsync(string path)
    {
        var separator = path.Contains('?') ? '&' : '?';
        await api.SendAsync(HttpMethod.Get, $"{path}{separator}page=1&pageSize=1", null);
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "totalCount", out var total));
        return total.GetInt32();
    }

    private static IEnumerable<JsonElement> Items(JsonElement body) =>
        (body.ValueKind == JsonValueKind.Array ? body : body.GetProperty("items")).EnumerateArray();

    private static int IdOf(JsonElement item) => item.GetProperty("id").GetInt32();

    private static string MemberBody(string email) =>
        JsonSerializer.Serialize(new
        {
            firstName = "Ida",
            middleName = "Tenant",
            lastName = "Tester",
            age = 30,
            address = "1 Test Street, Testville",
            email,
            phoneNumber = "555-0199",
            status = 1,
        });

    private async Task SignInAsync(string email, string password)
    {
        state.AccessToken = null;
        await api.SendAsync(HttpMethod.Post, "/api/auth/login", JsonSerializer.Serialize(new { email, password }));
        Assert.True(api.StatusCode == 200, $"Sign-in as {email} failed with status {api.StatusCode}.");
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "accessToken", out var accessToken));
        state.AccessToken = accessToken.GetString();
    }

    private async Task AsAdminAsync(Func<Task> action) =>
        await AsAdminAsync(async () =>
        {
            await action();
            return 0;
        });

    private async Task<T> AsAdminAsync<T>(Func<Task<T>> action)
    {
        var token = state.AccessToken;
        await apiSteps.GivenIAmSignedInAsTheAdmin();
        try
        {
            return await action();
        }
        finally
        {
            state.AccessToken = token;
        }
    }
}
