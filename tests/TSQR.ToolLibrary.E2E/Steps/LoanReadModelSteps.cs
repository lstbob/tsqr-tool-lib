using System.Globalization;
using System.Text.Json;
using Reqnroll;
using TSQR.ToolLibrary.E2E.Support;

namespace TSQR.ToolLibrary.E2E.Steps;

[Binding]
public sealed class LoanReadModelSteps(ScenarioState state, ToolLibraryApi api, ToolLibraryState tool, ApiSteps apiSteps)
{
    private const string LoansPage = "/api/loans?page=1&pageSize=100";

    [Given("I loaned the registered item to member {int}")]
    public async Task GivenILoanedTheRegisteredItemToMember(int memberId)
    {
        await api.SendAsync(
            HttpMethod.Post,
            "/api/tools/loan",
            JsonSerializer.Serialize(new { itemId = tool.ItemId, memberId }));
        Assert.True(api.StatusCode == 201, $"Loaning the item to member {memberId} failed with status {api.StatusCode}.");
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "loanId", out var id), "The loan response has no loanId.");
        tool.LoanId = JsonValues.ReadId(id);
        Assert.True(state.Response!.Headers.Location is not null, "The loan response has no Location header.");
        tool.LoanLocation = state.Response.Headers.Location!.ToString();

        await api.SendAsync(HttpMethod.Get, tool.LoanLocation, null);
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "dueDate", out var due), "The loan has no dueDate.");
        tool.LoanDueDate = JsonValues.AsText(due);
    }

    [Given("I returned the registered item")]
    public async Task GivenIReturnedTheRegisteredItem()
    {
        await api.SendAsync(
            HttpMethod.Post,
            "/api/tools/return",
            JsonSerializer.Serialize(new { itemId = tool.ItemId, returnedCondition = 2 }));
        Assert.Equal(200, api.StatusCode);
    }

    [Given("I am signed in as the staff of community 2")]
    public async Task GivenIAmSignedInAsTheStaffOfCommunity2()
    {
        state.AccessToken = null;
        await api.SendAsync(
            HttpMethod.Post,
            "/api/auth/login",
            JsonSerializer.Serialize(new { email = E2EConfig.Community2Email, password = E2EConfig.Community2Password }));
        Assert.True(api.StatusCode == 200, $"Sign-in as the staff of community 2 failed with status {api.StatusCode}.");
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "accessToken", out var token));
        state.AccessToken = token.GetString();
    }

    [When("I list loans")]
    public Task WhenIListLoans() => api.SendAsync(HttpMethod.Get, LoansPage, null);

    [When("I list the loans of the registered tool")]
    public Task WhenIListTheLoansOfTheRegisteredTool() =>
        api.SendAsync(HttpMethod.Get, $"{LoansPage}&toolId={tool.ToolId}", null);

    [When("I list the loans of the registered tool with status {int}")]
    public Task WhenIListTheLoansOfTheRegisteredToolWithStatus(int status) =>
        api.SendAsync(HttpMethod.Get, $"{LoansPage}&toolId={tool.ToolId}&status={status}", null);

    [When("I read the loan at the returned location")]
    public Task WhenIReadTheLoanAtTheReturnedLocation() =>
        api.SendAsync(HttpMethod.Get, tool.LoanLocation, null);

    [When("I read the loan of member {int}")]
    public Task WhenIReadTheLoanOfMember(int memberId) =>
        api.SendAsync(HttpMethod.Get, $"/api/loans/{tool.LoanId}", null);

    [When("I renew the loan by the returned loan id")]
    public Task WhenIRenewTheLoanByTheReturnedLoanId() =>
        api.SendAsync(HttpMethod.Post, $"/api/loans/{tool.LoanId}/renew", null);

    [Then("the response header {string} points to the new loan")]
    public void ThenTheResponseHeaderPointsToTheNewLoan(string name)
    {
        Assert.True(state.Response!.Headers.TryGetValues(name, out var values), $"The response has no header \"{name}\".");
        var expected = $"/api/loans/{tool.LoanId.ToString(CultureInfo.InvariantCulture)}";
        Assert.EndsWith(expected, string.Join(",", values!), StringComparison.Ordinal);
    }

    [Then("the response JSON {string} is the returned loan id")]
    public void ThenTheResponseJsonIsTheReturnedLoanId(string jsonPath)
    {
        Assert.True(JsonValues.TryResolve(api.ParseBody(), jsonPath, out var element), $"The response JSON has no value at \"{jsonPath}\".");
        Assert.Equal(tool.LoanId, JsonValues.ReadId(element));
    }

    [Then("the loans of the registered tool list has {int} items")]
    public async Task ThenTheLoansOfTheRegisteredToolListHasItems(int count)
    {
        await api.SendAsync(HttpMethod.Get, $"{LoansPage}&toolId={tool.ToolId}&status=1", null);
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "items", out var items));
        Assert.Equal(count, items.GetArrayLength());
    }

    [Then("the response JSON {string} has at most {int} items")]
    public void ThenTheResponseJsonHasAtMostItems(string jsonPath, int count)
    {
        Assert.True(JsonValues.TryResolve(api.ParseBody(), jsonPath, out var items), $"The response JSON has no value at \"{jsonPath}\".");
        Assert.Equal(JsonValueKind.Array, items.ValueKind);
        Assert.True(items.GetArrayLength() <= count, $"The array at \"{jsonPath}\" has {items.GetArrayLength()} items.");
    }

    [Then("the response JSON {string} does not contain the returned loan id")]
    public void ThenTheResponseJsonDoesNotContainTheReturnedLoanId(string jsonPath) =>
        Assert.DoesNotContain(tool.LoanId, LoanIds(jsonPath));

    [Then("the response JSON {string} does not contain the loan of member {int}")]
    public void ThenTheResponseJsonDoesNotContainTheLoanOfMember(string jsonPath, int memberId) =>
        Assert.DoesNotContain(tool.LoanId, LoanIds(jsonPath));

    [Then("the response JSON {string} contains the loan of member {int}")]
    public void ThenTheResponseJsonContainsTheLoanOfMember(string jsonPath, int memberId) =>
        Assert.Contains(tool.LoanId, LoanIds(jsonPath));

    [Then("every item in the response JSON {string} has {string} {string}")]
    public void ThenEveryItemHas(string jsonPath, string property, string value)
    {
        Assert.True(JsonValues.TryResolve(api.ParseBody(), jsonPath, out var items), $"The response JSON has no value at \"{jsonPath}\".");
        foreach (var item in items.EnumerateArray())
        {
            Assert.True(item.TryGetProperty(property, out var child), $"An item has no \"{property}\".");
            Assert.Equal(value, JsonValues.AsText(child));
        }
    }

    [Then("the loan due date is extended")]
    public async Task ThenTheLoanDueDateIsExtended()
    {
        var before = ParseDate(tool.LoanDueDate);
        await apiSteps.GivenIAmSignedInAsTheAdmin();
        await api.SendAsync(HttpMethod.Get, $"/api/loans/{tool.LoanId}", null);
        Assert.Equal(200, api.StatusCode);
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "dueDate", out var due));
        Assert.True(ParseDate(JsonValues.AsText(due)) > before, "The loan due date was not extended.");
    }

    private List<int> LoanIds(string jsonPath)
    {
        Assert.True(JsonValues.TryResolve(api.ParseBody(), jsonPath, out var items), $"The response JSON has no value at \"{jsonPath}\".");
        return items.EnumerateArray()
            .Select(item => JsonValues.ReadId(item.GetProperty("loanId")))
            .ToList();
    }

    private static DateTime ParseDate(string text) =>
        DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
