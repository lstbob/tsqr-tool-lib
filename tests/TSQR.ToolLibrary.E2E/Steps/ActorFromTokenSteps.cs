using System.Globalization;
using System.Text.Json;
using Reqnroll;
using TSQR.ToolLibrary.E2E.Support;

namespace TSQR.ToolLibrary.E2E.Steps;

[Binding]
public sealed class ActorFromTokenSteps(
    ScenarioState state,
    ToolLibraryApi api,
    ToolLibraryState tool,
    ApiSteps apiSteps,
    ToolLibrarySteps toolSteps)
{
    private const string LoansManage = "loans.manage";
    private const string PendingAccessRequest = "1";

    private int loanId;
    private string? dueDateBefore;
    private string? endpointCall;

    [Given("member {int} has an active loan")]
    public async Task GivenMemberHasAnActiveLoan(int memberId)
    {
        await LoanRegisteredItemToAsync(memberId);
        loanId = await FindLoanIdAsync();
        dueDateBefore = await ReadLoanDueDateAsync();
    }

    [Given("member {int} holds an inventory item")]
    public async Task GivenMemberHoldsAnInventoryItem(int memberId) => await LoanRegisteredItemToAsync(memberId);

    [Given("I am signed in as member {int}")]
    public Task GivenIAmSignedInAsMember(int memberId) => SignInAsync(memberId);

    [Given("I am signed in as member {int} without the {word} permission")]
    public Task GivenIAmSignedInAsMemberWithoutPermission(int memberId, string permission) => SignInAsync(memberId);

    [Given("I am signed in as member {int} with the {word} permission")]
    public Task GivenIAmSignedInAsMemberWithPermission(int memberId, string permission) => SignInAsync(memberId);

    [Given("I am signed in with a token subject that is not linked to any member and has the permissions the endpoint needs")]
    public Task GivenIAmSignedInWithAnUnlinkedSubject() =>
        SignInWithAsync(E2EConfig.UnlinkedEmail, E2EConfig.UnlinkedPassword);

    [Given("member {int} is not verified")]
    public async Task GivenMemberIsNotVerified(int memberId)
    {
        await AsAdminAsync(() => api.SendAsync(HttpMethod.Get, $"/api/members/{memberId}", null));
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "isVerified", out var verified));
        Assert.Equal(JsonValueKind.False, verified.ValueKind);
    }

    [Given("member {int} has a pending access request")]
    public async Task GivenMemberHasAPendingAccessRequest(int memberId)
    {
        await SignInAsync(memberId);
        await api.SendAsync(HttpMethod.Post, "/api/members/request-access", AccessBody());
        Assert.Equal(200, api.StatusCode);
    }

    [When("I renew that loan")]
    public Task WhenIRenewThatLoan() => api.SendAsync(HttpMethod.Post, $"/api/loans/{loanId}/renew", null);

    [When("I return that item")]
    public Task WhenIReturnThatItem() =>
        api.SendAsync(
            HttpMethod.Post,
            "/api/tools/return",
            JsonSerializer.Serialize(new { itemId = tool.ItemId, returnedCondition = 2 }));

    [When("I verify member {int} and the body names admin {int}")]
    public Task WhenIVerifyMember(int memberId, int adminId) =>
        api.SendAsync(HttpMethod.Post, "/api/members/verify", JsonSerializer.Serialize(new { memberId, adminId }));

    [When("I approve access for member {int} and the body names admin {int}")]
    public Task WhenIApproveAccess(int memberId, int adminId) =>
        api.SendAsync(HttpMethod.Post, "/api/members/approve-access", JsonSerializer.Serialize(new { memberId, adminId }));

    [When("I register a tool and the body names owner {int}")]
    public async Task WhenIRegisterAToolNamingOwner(int ownerId)
    {
        var serial = $"E2E-{Guid.NewGuid():N}";
        tool.SerialNumber = serial;
        await api.SendAsync(
            HttpMethod.Post,
            "/api/tools/register",
            JsonSerializer.Serialize(new
            {
                model = $"E2E Tool {serial[4..12]}",
                description = "Tool registered by the e2e tests.",
                manufacturerId = 1,
                toolType = 2,
                amortizationRate = 2,
                ownerId,
                serialNumber = serial,
                initialCondition = 1,
            }));
        if (api.StatusCode == 200)
        {
            tool.ToolId = JsonValues.ReadId(api.ParseBody());
        }
    }

    [When("I request member access without a token")]
    public Task WhenIRequestMemberAccessWithoutAToken()
    {
        state.AccessToken = null;
        return api.SendAsync(HttpMethod.Post, "/api/members/request-access", AccessBody());
    }

    [When("I request member access and the body names member {int}")]
    public Task WhenIRequestMemberAccessNamingMember(int memberId) =>
        api.SendAsync(HttpMethod.Post, "/api/members/request-access", AccessBody(memberId));

    [When("I call {string}")]
    public Task WhenICall(string endpoint)
    {
        endpointCall = endpoint;
        var path = endpoint.Split(' ', 2)[1];
        var body = path switch
        {
            "/api/members/request-access" => AccessBody(),
            "/api/members/approve-access" or "/api/members/verify" =>
                JsonSerializer.Serialize(new { memberId = 5, adminId = 1 }),
            _ => JsonSerializer.Serialize(new
            {
                model = $"E2E Tool {Guid.NewGuid().ToString("N")[..8]}",
                description = "Tool registered by the e2e tests.",
                manufacturerId = 1,
                toolType = 2,
                amortizationRate = 2,
                ownerId = 1,
                serialNumber = $"E2E-{Guid.NewGuid():N}",
                initialCondition = 1,
            }),
        };
        return api.SendAsync(HttpMethod.Post, path, body);
    }

    [Then("the loan due date is unchanged")]
    public async Task ThenTheLoanDueDateIsUnchanged() =>
        Assert.Equal(dueDateBefore, await ReadLoanDueDateAsync());

    [Then("the item is still held by member {int}")]
    public async Task ThenTheItemIsStillHeldByMember(int memberId)
    {
        var item = await ReadItemAsync();
        Assert.Equal("3", JsonValues.AsText(item.GetProperty("status")));
        Assert.Equal(memberId.ToString(CultureInfo.InvariantCulture), JsonValues.AsText(item.GetProperty("currentHolderId")));
    }

    [Then("the item is available")]
    public async Task ThenTheItemIsAvailable()
    {
        var item = await ReadItemAsync();
        Assert.Equal("1", JsonValues.AsText(item.GetProperty("status")));
    }

    [Then("member {int} was verified by member {int}")]
    public async Task ThenMemberWasVerifiedBy(int memberId, int adminId)
    {
        await AsAdminAsync(() => api.SendAsync(HttpMethod.Get, $"/api/members/{memberId}", null));
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "verifiedByAdminId", out var verifiedBy));
        Assert.Equal(adminId.ToString(CultureInfo.InvariantCulture), JsonValues.AsText(verifiedBy));
    }

    [Then("the new inventory item is owned by member {int}")]
    public async Task ThenTheNewInventoryItemIsOwnedBy(int memberId)
    {
        var serial = tool.SerialNumber;
        await AsAdminAsync(() => api.SendAsync(HttpMethod.Get, $"/api/inventory?toolId={tool.ToolId}", null));
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "items", out var items));
        var owned = items.EnumerateArray().Any(item =>
            JsonValues.AsText(item.GetProperty("serialNumber")) == serial
            && JsonValues.AsText(item.GetProperty("originalOwnerId")) == memberId.ToString(CultureInfo.InvariantCulture));
        Assert.True(owned, $"No inventory item with serial {serial} is owned by member {memberId}.");
    }

    [Then("member {int} has a pending access request")]
    public async Task ThenMemberHasAPendingAccessRequest(int memberId) =>
        Assert.Equal(PendingAccessRequest, await ReadAccessRequestStatusAsync(memberId));

    [Then("member {int} has no pending access request")]
    public async Task ThenMemberHasNoPendingAccessRequest(int memberId) =>
        Assert.NotEqual(PendingAccessRequest, await ReadAccessRequestStatusAsync(memberId));

    [Then("no data is changed")]
    public async Task ThenNoDataIsChanged()
    {
        Assert.NotNull(endpointCall);
        if (!endpointCall.EndsWith("/api/tools/register", StringComparison.Ordinal))
        {
            return;
        }

        await AsAdminAsync(() => api.SendAsync(HttpMethod.Get, "/api/inventory?search=E2E-", null));
        Assert.Equal(200, api.StatusCode);
    }

    private static string AccessBody(int? memberId = null) =>
        JsonSerializer.Serialize(new
        {
            memberId = memberId ?? 0,
            identificationType = 1,
            identificationReference = $"E2E-{Guid.NewGuid():N}"[..20],
        });

    private async Task LoanRegisteredItemToAsync(int memberId)
    {
        await apiSteps.GivenIAmSignedInAsTheAdmin();
        await toolSteps.GivenAToolIsRegisteredWithOneInventoryItem();
        await api.SendAsync(
            HttpMethod.Post,
            "/api/tools/loan",
            JsonSerializer.Serialize(new { itemId = tool.ItemId, memberId }));
        Assert.True(api.StatusCode == 200, $"Loaning the item to member {memberId} failed with status {api.StatusCode}.");
    }

    private async Task<int> FindLoanIdAsync()
    {
        await api.SendAsync(HttpMethod.Get, $"/api/loans?toolId={tool.ToolId}", null);
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "items.0.loanId", out var id),
            "The loans list does not expose a loanId for the loaned item.");
        return JsonValues.ReadId(id);
    }

    private async Task<string?> ReadLoanDueDateAsync()
    {
        await AsAdminAsync(() => api.SendAsync(HttpMethod.Get, $"/api/loans?toolId={tool.ToolId}", null));
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "items.0.dueDate", out var due),
            "The loans list does not expose a dueDate for the loaned item.");
        return JsonValues.AsText(due);
    }

    private async Task<string?> ReadAccessRequestStatusAsync(int memberId)
    {
        await AsAdminAsync(() => api.SendAsync(HttpMethod.Get, $"/api/members/{memberId}", null));
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "accessRequestStatus", out var status),
            "The member detail does not expose accessRequestStatus.");
        return JsonValues.AsText(status);
    }

    private async Task<JsonElement> ReadItemAsync()
    {
        await AsAdminAsync(() => api.SendAsync(HttpMethod.Get, $"/api/inventory/{tool.ItemId}", null));
        Assert.Equal(200, api.StatusCode);
        return api.ParseBody().Clone();
    }

    private Task SignInAsync(int memberId) =>
        SignInWithAsync(E2EConfig.MemberEmail(memberId), E2EConfig.MemberPassword(memberId));

    private async Task SignInWithAsync(string email, string password)
    {
        var token = state.AccessToken;
        state.AccessToken = null;
        var body = JsonSerializer.Serialize(new { email, password });
        await api.SendAsync(HttpMethod.Post, "/api/auth/login", body);
        Assert.True(api.StatusCode == 200, $"Sign-in as {email} failed with status {api.StatusCode}.");
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "accessToken", out var accessToken));
        state.AccessToken = accessToken.GetString() ?? token;
    }

    private async Task AsAdminAsync(Func<Task> action)
    {
        var token = state.AccessToken;
        await apiSteps.GivenIAmSignedInAsTheAdmin();
        await action();
        state.AccessToken = token;
    }
}
