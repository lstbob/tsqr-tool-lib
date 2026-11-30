using System.Net;
using System.Net.Http.Json;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class MemberIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Register_member_persists_member()
    {
        var email = $"it-{Guid.NewGuid():N}@example.test";
        using var client = ClientWith("members.register");

        var response = await client.PostAsJsonAsync(
            "/api/members/register",
            new
            {
                FirstName = "Ida",
                MiddleName = "Integration",
                LastName = "Tester",
                Age = 30,
                Address = "1 Test Street, Testville",
                Email = email,
                PhoneNumber = "555-0199",
                Status = 1,
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var memberId = ReadId(await ReadJsonAsync(response));

        var status = await Database.ScalarAsync<int>(
            "SELECT Status FROM Members WHERE Id = @id AND Email = @email AND LastName = 'Tester'",
            ("id", memberId),
            ("email", email));
        Assert.Equal(1, status);
    }

    [Fact]
    public Task List_members_returns_one_page_and_total_count() =>
        AssertPageAsync("/api/members", "SELECT count(*) FROM Members");
}
