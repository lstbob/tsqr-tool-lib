using System.Globalization;
using System.Text.Json;
using Reqnroll;
using TSQR.ToolLibrary.E2E.Support;

namespace TSQR.ToolLibrary.E2E.Steps;

[Binding]
public sealed class ToolLibrarySteps(ToolLibraryApi api, ToolLibraryState tool)
{
    [Given("a tool is registered with one inventory item")]
    public async Task GivenAToolIsRegisteredWithOneInventoryItem()
    {
        var unique = Guid.NewGuid();
        tool.Model = $"E2E Tool {unique.ToString("N")[..8]}";
        tool.SerialNumber = $"E2E-{unique:N}";
        var body = JsonSerializer.Serialize(new
        {
            model = tool.Model,
            description = "Tool registered by the e2e tests.",
            manufacturerId = 1,
            toolType = 2,
            amortizationRate = 2,
            serialNumber = tool.SerialNumber,
            initialCondition = 1,
        });
        await api.SendAsync(HttpMethod.Post, "/api/tools/register", body);
        Assert.True(api.StatusCode == 200, $"Tool registration failed with status {api.StatusCode}: {Body()}");
        tool.ToolId = JsonValues.ReadId(api.ParseBody());

        await api.SendAsync(HttpMethod.Get, $"/api/inventory?toolId={tool.ToolId}", null);
        Assert.True(api.StatusCode == 200, $"The inventory list failed with status {api.StatusCode}: {Body()}");
        Assert.True(JsonValues.TryResolve(api.ParseBody(), "items.0.id", out var itemId),
            $"The registered tool {tool.ToolId} has no inventory item.");
        tool.ItemId = JsonValues.ReadId(itemId);
    }

    [When("I read the registered tool")]
    public Task WhenIReadTheRegisteredTool() => api.SendAsync(HttpMethod.Get, $"/api/tools/{tool.ToolId}", null);

    [When("I read the inventory item of the registered tool")]
    public Task WhenIReadTheInventoryItemOfTheRegisteredTool() =>
        api.SendAsync(HttpMethod.Get, $"/api/inventory/{tool.ItemId}", null);

    [When("I reserve the registered item for member {int}")]
    public async Task WhenIReserveTheRegisteredItemForMember(int memberId)
    {
        var body = JsonSerializer.Serialize(new
        {
            itemId = tool.ItemId,
            memberId,
            reservationDate = DateTime.UtcNow.AddDays(1).ToString("o", CultureInfo.InvariantCulture),
        });
        await api.SendAsync(HttpMethod.Post, "/api/reservations/create", body);
        if (api.StatusCode == 200)
        {
            tool.ReservationId = JsonValues.ReadId(api.ParseBody());
            tool.ReservationIdsByMember[memberId] = tool.ReservationId;
        }
    }

    [When("I confirm pickup of the reservation of member {int}")]
    public Task WhenIConfirmPickupOfTheReservationOfMember(int memberId) =>
        api.SendAsync(HttpMethod.Post, "/api/reservations/confirm-pickup",
            JsonSerializer.Serialize(new { reservationId = tool.ReservationIdsByMember[memberId] }));

    [When("I cancel the reservation of member {int}")]
    public Task WhenICancelTheReservationOfMember(int memberId) =>
        api.SendAsync(HttpMethod.Post, "/api/reservations/cancel",
            JsonSerializer.Serialize(new { reservationId = tool.ReservationIdsByMember[memberId] }));

    [When("I read the reservation of member {int}")]
    public Task WhenIReadTheReservationOfMember(int memberId) =>
        api.SendAsync(HttpMethod.Get, $"/api/reservations/{tool.ReservationIdsByMember[memberId]}", null);

    [When("I read the reservation I created")]
    public Task WhenIReadTheReservationICreated() =>
        api.SendAsync(HttpMethod.Get, $"/api/reservations/{tool.ReservationId}", null);

    [When("I loan the registered item to member {int}")]
    public async Task WhenILoanTheRegisteredItemToMember(int memberId)
    {
        await api.SendAsync(HttpMethod.Post, "/api/tools/loan", JsonSerializer.Serialize(new { itemId = tool.ItemId, memberId }));
        if (api.StatusCode == 201
            && JsonValues.TryResolve(api.ParseBody(), "loanId", out var loanId))
        {
            tool.LoanId = JsonValues.ReadId(loanId);
        }
    }

    [When("I return the registered item")]
    public Task WhenIReturnTheRegisteredItem() =>
        api.SendAsync(HttpMethod.Post, "/api/tools/return", JsonSerializer.Serialize(new { itemId = tool.ItemId, returnedCondition = 2 }));

    [Then("the response JSON {string} is the registered {string}")]
    public void ThenTheResponseJsonIsTheRegistered(string jsonPath, string name)
    {
        var expected = name switch
        {
            "tool id" or "tool" => tool.ToolId.ToString(CultureInfo.InvariantCulture),
            "item id" or "item" => tool.ItemId.ToString(CultureInfo.InvariantCulture),
            "model" => tool.Model,
            "serial number" => tool.SerialNumber,
            _ => throw new ArgumentException($"Unknown registered value \"{name}\"."),
        };
        Assert.True(JsonValues.TryResolve(api.ParseBody(), jsonPath, out var element), $"The response JSON has no value at \"{jsonPath}\".");
        Assert.Equal(expected, JsonValues.AsText(element));
    }

    private string? Body() => api.ParseBodyText();
}
