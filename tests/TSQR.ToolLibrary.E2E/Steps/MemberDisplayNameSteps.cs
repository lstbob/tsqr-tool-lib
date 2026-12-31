using System.Text.Json;
using Reqnroll;
using TSQR.ToolLibrary.E2E.Support;

namespace TSQR.ToolLibrary.E2E.Steps;

[Binding]
public sealed class MemberDisplayNameSteps(ToolLibraryApi api)
{
    private int? registeredMemberId;

    [When("I register a member named {string} {string} {string} without age and address")]
    public Task WhenIRegisterAMemberWithoutAgeAndAddress(string first, string middle, string last) =>
        RegisterAsync(first, middle, last);

    [When("I register a member with the email {string} and the phone number {string}")]
    public Task WhenIRegisterAMemberWithTheEmailAndThePhoneNumber(string email, string phone) =>
        RegisterAsync("Ada", "", "Lovelace", email, phone);

    [Given("I registered a member named {string} {string} {string}")]
    public async Task GivenIRegisteredAMemberNamed(string first, string middle, string last)
    {
        await RegisterAsync(first, middle, last);
        Assert.Equal(200, api.StatusCode);
    }

    [When("I read the registered member")]
    public Task WhenIReadTheRegisteredMember()
    {
        Assert.NotNull(registeredMemberId);
        return api.SendAsync(HttpMethod.Get, $"/api/members/{registeredMemberId}", null);
    }

    private Task RegisterAsync(string first, string middle, string last) =>
        RegisterAsync(first, middle, last, $"names-{Guid.NewGuid():N}@example.test", "555-0100");

    private async Task RegisterAsync(string first, string middle, string last, string email, string phone)
    {
        var body = JsonSerializer.Serialize(new
        {
            firstName = first,
            middleName = middle,
            lastName = last,
            email,
            phoneNumber = phone,
            status = 1,
        });
        await api.SendAsync(HttpMethod.Post, "/api/members/register", body);
        if (api.StatusCode != 200)
            return;

        var payload = api.ParseBody();
        registeredMemberId = payload.ValueKind == JsonValueKind.Number
            ? payload.GetInt32()
            : payload.EnumerateObject().First(p => p.Name.Equals("value", StringComparison.OrdinalIgnoreCase)).Value.GetInt32();
    }
}
