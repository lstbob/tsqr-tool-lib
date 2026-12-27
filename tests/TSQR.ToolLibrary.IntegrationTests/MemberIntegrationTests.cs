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
        AssertPageAsync("/api/members", "SELECT count(*) FROM Members WHERE CommunityId = 1");

    [Fact]
    public async Task Request_then_approve_access_verifies_member_after_reload()
    {
        var memberId = await RegisterMemberAsync();
        var adminId = await RegisterMemberAsync();

        await RequestAccessAsync(memberId, 2, "PIC-42");

        Assert.Equal(1, await Database.ScalarAsync<int>(
            "SELECT AccessRequestStatus FROM Members WHERE Id = @id", ("id", memberId)));
        Assert.Equal(2, await Database.ScalarAsync<int>(
            "SELECT IdentificationType FROM Members WHERE Id = @id", ("id", memberId)));
        Assert.Equal("PIC-42", await Database.ScalarAsync<string>(
            "SELECT IdentificationReference FROM Members WHERE Id = @id", ("id", memberId)));

        var adminSubject = Guid.NewGuid();
        await LinkMemberAsync(adminSubject, adminId);
        using var admin = ClientFor(adminSubject, "members.manage");
        var response = await admin.PostAsJsonAsync(
            "/api/members/approve-access", new { MemberId = memberId });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await Database.ScalarAsync<bool>(
            "SELECT IsVerified FROM Members WHERE Id = @id", ("id", memberId)));
        Assert.Equal(2, await Database.ScalarAsync<int>(
            "SELECT AccessRequestStatus FROM Members WHERE Id = @id", ("id", memberId)));
    }

    [Fact]
    public async Task Get_member_returns_access_request_status_pending_after_request()
    {
        var memberId = await RegisterMemberAsync();
        await RequestAccessAsync(memberId, 1, "VID-7");

        using var client = ClientWith();
        var response = await client.GetAsync($"/api/members/{memberId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, (await ReadJsonAsync(response)).GetProperty("accessRequestStatus").GetInt32());
    }

    [Fact]
    public async Task Get_member_returns_access_request_status_zero_before_request()
    {
        var memberId = await RegisterMemberAsync();

        using var client = ClientWith();
        var response = await client.GetAsync($"/api/members/{memberId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, (await ReadJsonAsync(response)).GetProperty("accessRequestStatus").GetInt32());
    }

    [Fact]
    public async Task Request_access_twice_is_rejected_as_already_pending()
    {
        var memberId = await RegisterMemberAsync();
        var subject = await RequestAccessAsync(memberId, 2, "PIC-42");

        using var client = ClientFor(subject);
        var response = await client.PostAsJsonAsync(
            "/api/members/request-access",
            new { IdentificationType = 2, IdentificationReference = "PIC-43" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "Access request is already pending.",
            (await ReadJsonAsync(response)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Verify_member_stores_verified_active_row()
    {
        var memberId = await RegisterMemberAsync();
        var adminId = await RegisterMemberAsync();
        var adminSubject = Guid.NewGuid();
        await LinkMemberAsync(adminSubject, adminId);
        using var admin = ClientFor(adminSubject, "members.manage");

        var response = await admin.PostAsJsonAsync("/api/members/verify", new { MemberId = memberId });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await Database.ScalarAsync<bool>(
            "SELECT IsVerified FROM Members WHERE Id = @id", ("id", memberId)));
        Assert.Equal(1, await Database.ScalarAsync<int>(
            "SELECT Status FROM Members WHERE Id = @id", ("id", memberId)));
    }

    [Fact]
    public async Task Suspend_banned_member_is_rejected_and_row_is_unchanged()
    {
        var memberId = await RegisterMemberAsync();
        using var admin = ClientWith("members.manage");

        var ban = await admin.PostAsJsonAsync("/api/members/ban", new { MemberId = memberId });
        Assert.Equal(HttpStatusCode.OK, ban.StatusCode);

        var suspend = await admin.PostAsJsonAsync("/api/members/suspend", new { MemberId = memberId });

        Assert.Equal(HttpStatusCode.BadRequest, suspend.StatusCode);
        Assert.Equal(3, await Database.ScalarAsync<int>(
            "SELECT Status FROM Members WHERE Id = @id", ("id", memberId)));
    }

    private async Task<int> RegisterMemberAsync()
    {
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
                Email = $"it-{Guid.NewGuid():N}@example.test",
                PhoneNumber = "555-0199",
                Status = 1,
            });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ReadId(await ReadJsonAsync(response));
    }

    private async Task<Guid> RequestAccessAsync(int memberId, int identificationType, string reference)
    {
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, memberId);
        using var client = ClientFor(subject);
        var response = await client.PostAsJsonAsync(
            "/api/members/request-access",
            new { IdentificationType = identificationType, IdentificationReference = reference });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return subject;
    }
}
