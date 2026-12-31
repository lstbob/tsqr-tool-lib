using Reqnroll;
using TSQR.ToolLibrary.E2E.Support;

namespace TSQR.ToolLibrary.E2E.Steps;

[Binding]
public sealed class JsonSteps(ToolLibraryApi api)
{
    [Then("the response JSON {string} has {int} items")]
    public void ThenTheResponseJsonHasItems(string jsonPath, int count)
    {
        var element = Resolve(jsonPath);
        Assert.Equal(System.Text.Json.JsonValueKind.Array, element.ValueKind);
        Assert.Equal(count, element.GetArrayLength());
    }

    [Then("the response JSON {string} is at least {int}")]
    public void ThenTheResponseJsonIsAtLeast(string jsonPath, int minimum)
    {
        var element = Resolve(jsonPath);
        Assert.Equal(System.Text.Json.JsonValueKind.Number, element.ValueKind);
        Assert.True(element.GetInt64() >= minimum, $"The value at \"{jsonPath}\" was {element.GetRawText()}, expected at least {minimum}.");
    }

    [Then("the response JSON {string} has an item where {string} is {string}")]
    public void ThenTheResponseJsonHasAnItemWhere(string jsonPath, string property, string value)
    {
        var element = Resolve(jsonPath);
        Assert.Equal(System.Text.Json.JsonValueKind.Array, element.ValueKind);
        var found = element.EnumerateArray().Any(item =>
            item.ValueKind == System.Text.Json.JsonValueKind.Object
            && item.TryGetProperty(property, out var child)
            && JsonValues.AsText(child) == value);
        Assert.True(found, $"The array at \"{jsonPath}\" has no item where \"{property}\" is \"{value}\".");
    }

    [Then("the response JSON does not have {string}")]
    public void ThenTheResponseJsonDoesNotHave(string jsonPath)
    {
        Assert.False(JsonValues.TryResolve(api.ParseBody(), jsonPath, out _), $"The response JSON has a value at \"{jsonPath}\".");
    }

    [Then("the response JSON {string} has no item with {string}")]
    public void ThenTheResponseJsonHasNoItemWith(string jsonPath, string property)
    {
        var element = Resolve(jsonPath);
        Assert.Equal(System.Text.Json.JsonValueKind.Array, element.ValueKind);
        Assert.NotEqual(0, element.GetArrayLength());
        var offender = element.EnumerateArray().Any(item =>
            item.ValueKind == System.Text.Json.JsonValueKind.Object && item.TryGetProperty(property, out _));
        Assert.False(offender, $"An item in \"{jsonPath}\" has the property \"{property}\".");
    }

    private System.Text.Json.JsonElement Resolve(string jsonPath)
    {
        Assert.True(JsonValues.TryResolve(api.ParseBody(), jsonPath, out var element), $"The response JSON has no value at \"{jsonPath}\".");
        return element;
    }
}
