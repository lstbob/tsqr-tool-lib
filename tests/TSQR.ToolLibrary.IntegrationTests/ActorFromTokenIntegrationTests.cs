using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TSQR.Common.Authorization;
using TSQR.Common.Interactors;
using TSQR.Common.Results;
using TSQR.ToolLibrary.Application.Member.Commands;
using TSQR.ToolLibrary.IntegrationTests.Support;
using TSQR.ToolLibrary.WebApi.Controllers;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class ActorFromTokenIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    private const int ForgedActorId = 99;

    [Fact]
    public async Task Renew_over_HTTP_by_a_non_borrower_is_forbidden()
    {
        var borrower = await CreateMemberAsync();
        var (loanId, _) = await CreateActiveLoanAsync(borrower);
        var dueBefore = await DueDateAsync(loanId);
        var subject = Guid.NewGuid();
        await CreateLinkedMemberAsync(subject);
        using var client = ClientFor(subject);

        var response = await client.PostAsync($"/api/loans/{loanId}/renew", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(dueBefore, await DueDateAsync(loanId));
        Assert.Equal(0, await Database.ScalarAsync<int>("SELECT RenewalCount FROM Loans WHERE Id = @id", ("id", loanId)));
    }

    [Fact]
    public async Task The_borrower_renews_their_own_loan_over_HTTP()
    {
        var subject = Guid.NewGuid();
        var borrower = await CreateLinkedMemberAsync(subject);
        var (loanId, _) = await CreateActiveLoanAsync(borrower);
        var dueBefore = await DueDateAsync(loanId);
        using var client = ClientFor(subject);

        var response = await client.PostAsync($"/api/loans/{loanId}/renew", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await DueDateAsync(loanId) > dueBefore);
        Assert.Equal(1, await Database.ScalarAsync<int>("SELECT RenewalCount FROM Loans WHERE Id = @id", ("id", loanId)));
    }

    [Fact]
    public async Task Staff_with_loans_manage_renew_another_members_loan_over_HTTP()
    {
        var borrower = await CreateMemberAsync();
        var (loanId, _) = await CreateActiveLoanAsync(borrower);
        var dueBefore = await DueDateAsync(loanId);
        var subject = Guid.NewGuid();
        await CreateLinkedMemberAsync(subject);
        using var client = ClientFor(subject, Permissions.LoansManage);

        var response = await client.PostAsync($"/api/loans/{loanId}/renew", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await DueDateAsync(loanId) > dueBefore);
    }

    [Fact]
    public async Task Return_over_HTTP_by_a_non_holder_is_forbidden()
    {
        var holder = await CreateMemberAsync();
        var (_, itemId) = await CreateActiveLoanAsync(holder);
        var subject = Guid.NewGuid();
        await CreateLinkedMemberAsync(subject);
        using var client = ClientFor(subject, "tools.operate");

        var response = await client.PostAsJsonAsync("/api/tools/return", new { ItemId = itemId, ReturnedCondition = 2 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(3, await Database.ScalarAsync<int>("SELECT Status FROM InventoryItems WHERE Id = @id", ("id", itemId)));
        Assert.Equal(holder, await Database.ScalarAsync<int>("SELECT CurrentHolderId FROM InventoryItems WHERE Id = @id", ("id", itemId)));
        Assert.Equal(1, await Database.ScalarAsync<long>("SELECT count(*) FROM Loans WHERE ItemId = @id AND Status = 1", ("id", itemId)));
    }

    [Fact]
    public async Task Return_over_HTTP_by_the_holder_succeeds()
    {
        var subject = Guid.NewGuid();
        var holder = await CreateLinkedMemberAsync(subject);
        var (loanId, itemId) = await CreateActiveLoanAsync(holder);
        using var client = ClientFor(subject, "tools.operate");

        var response = await client.PostAsJsonAsync("/api/tools/return", new { ItemId = itemId, ReturnedCondition = 2 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, await Database.ScalarAsync<int>("SELECT Status FROM InventoryItems WHERE Id = @id", ("id", itemId)));
        Assert.Equal(2, await Database.ScalarAsync<int>("SELECT Status FROM Loans WHERE Id = @id", ("id", loanId)));
    }

    [Fact]
    public async Task Staff_with_loans_manage_return_an_item_another_member_holds_over_HTTP()
    {
        var holder = await CreateMemberAsync();
        var (_, itemId) = await CreateActiveLoanAsync(holder);
        var subject = Guid.NewGuid();
        await CreateLinkedMemberAsync(subject);
        using var client = ClientFor(subject, "tools.operate", Permissions.LoansManage);

        var response = await client.PostAsJsonAsync("/api/tools/return", new { ItemId = itemId, ReturnedCondition = 2 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, await Database.ScalarAsync<int>("SELECT Status FROM InventoryItems WHERE Id = @id", ("id", itemId)));
    }

    [Fact]
    public async Task Verify_records_the_token_member_as_the_admin()
    {
        var memberId = await CreateMemberAsync(verified: false);
        var subject = Guid.NewGuid();
        var adminId = await CreateLinkedMemberAsync(subject);
        using var client = ClientFor(subject, Permissions.MembersManage);

        var response = await client.PostAsJsonAsync(
            "/api/members/verify",
            new { MemberId = memberId, AdminId = ForgedActorId });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(adminId, await Database.ScalarAsync<int>(
            "SELECT VerifiedByAdminId FROM Members WHERE Id = @id", ("id", memberId)));
    }

    [Fact]
    public async Task Approve_access_records_the_token_member_as_the_admin()
    {
        var recorder = new Recorder();
        using var factory = RecordingFactory(recorder);
        var subject = Guid.NewGuid();
        var adminId = await CreateLinkedMemberAsync(subject);
        using var client = Authorized(factory, TestTokens.Create(subject, [Permissions.MembersManage]));

        var response = await client.PostAsJsonAsync(
            "/api/members/approve-access",
            new { MemberId = 5, AdminId = ForgedActorId });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var command = Assert.Single(recorder.Approvals);
        Assert.Equal(5, command.MemberId.Value);
        Assert.Equal(adminId, command.AdminId.Value);
    }

    [Fact]
    public async Task Register_tool_records_the_token_member_as_the_owner()
    {
        var serial = UniqueSerial();
        var subject = Guid.NewGuid();
        var ownerId = await CreateLinkedMemberAsync(subject);
        using var client = ClientFor(subject, "tools.manage");

        var response = await client.PostAsJsonAsync(
            "/api/tools/register",
            new
            {
                Model = $"Integration model {serial}",
                Description = "Integration test tool",
                ManufacturerId = 1,
                ToolType = 2,
                AmortizationRate = 2,
                OwnerId = ForgedActorId,
                SerialNumber = serial,
                InitialCondition = 2,
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ownerId, await Database.ScalarAsync<int>(
            "SELECT OriginalOwnerId FROM InventoryItems WHERE SerialNumber = @serial", ("serial", serial)));
    }

    [Fact]
    public async Task Request_access_needs_a_signed_in_caller()
    {
        using var client = Factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/members/request-access",
            new { IdentificationType = 1, IdentificationReference = "ID-1" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Request_access_applies_to_the_signed_in_member()
    {
        var recorder = new Recorder();
        using var factory = RecordingFactory(recorder);
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject);
        using var client = Authorized(factory, TestTokens.Create(subject, []));

        var response = await client.PostAsJsonAsync(
            "/api/members/request-access",
            new { MemberId = 6, IdentificationType = 1, IdentificationReference = "ID-1" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var command = Assert.Single(recorder.Requests);
        Assert.Equal(memberId, command.MemberId.Value);
    }

    [Theory]
    [InlineData("request-access")]
    [InlineData("approve-access")]
    [InlineData("verify")]
    [InlineData("register-tool")]
    public async Task A_token_subject_that_is_not_linked_to_a_member_is_forbidden(string endpoint)
    {
        var recorder = new Recorder();
        using var factory = RecordingFactory(recorder);
        var memberId = await CreateMemberAsync(verified: false);
        var serial = UniqueSerial();
        using var client = Authorized(
            factory, TestTokens.Create(Guid.NewGuid(), [Permissions.MembersManage, "tools.manage"]));

        var response = endpoint switch
        {
            "request-access" => await client.PostAsJsonAsync(
                "/api/members/request-access",
                new { MemberId = memberId, IdentificationType = 1, IdentificationReference = "ID-1" }),
            "approve-access" => await client.PostAsJsonAsync(
                "/api/members/approve-access", new { MemberId = memberId, AdminId = 1 }),
            "verify" => await client.PostAsJsonAsync(
                "/api/members/verify", new { MemberId = memberId, AdminId = 1 }),
            _ => await client.PostAsJsonAsync(
                "/api/tools/register",
                new
                {
                    Model = $"Integration model {serial}",
                    Description = "Integration test tool",
                    ManufacturerId = 1,
                    ToolType = 2,
                    AmortizationRate = 2,
                    OwnerId = 1,
                    SerialNumber = serial,
                    InitialCondition = 2,
                }),
        };

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(recorder.Approvals);
        Assert.Empty(recorder.Requests);
        Assert.False(await Database.ScalarAsync<bool>(
            "SELECT IsVerified FROM Members WHERE Id = @id", ("id", memberId)));
        Assert.Equal(0, await Database.ScalarAsync<long>(
            "SELECT count(*) FROM InventoryItems WHERE SerialNumber = @serial", ("serial", serial)));
    }

    private WebApplicationFactory<ToolsController> RecordingFactory(Recorder recorder) =>
        Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddScoped<IInteractor<ApproveMemberAccessCommand, Result>>(_ => new RecordingApprove(recorder));
                services.AddScoped<IInteractor<RequestMemberAccessCommand, Result>>(_ => new RecordingRequest(recorder));
            }));

    private static HttpClient Authorized(WebApplicationFactory<ToolsController> factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<(int LoanId, int ItemId)> CreateActiveLoanAsync(int memberId)
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        await Database.ExecuteAsync(
            @"UPDATE InventoryItems SET Status = 3, CurrentHolderId = @memberId, LastBorrowedDate = now() WHERE Id = @itemId",
            ("memberId", memberId),
            ("itemId", itemId));
        var loanId = await Database.ScalarAsync<int>(
            @"INSERT INTO Loans (MemberId, CheckoutDate, DueDate, ItemId, Status)
              VALUES (@memberId, now() - interval '2 days', now() + interval '3 days', @itemId, 1) RETURNING Id",
            ("memberId", memberId),
            ("itemId", itemId));
        return (loanId, itemId);
    }

    private Task<DateTime> DueDateAsync(int loanId) =>
        Database.ScalarAsync<DateTime>("SELECT DueDate FROM Loans WHERE Id = @id", ("id", loanId));

    private sealed class Recorder
    {
        public List<ApproveMemberAccessCommand> Approvals { get; } = [];

        public List<RequestMemberAccessCommand> Requests { get; } = [];
    }

    private sealed class RecordingApprove(Recorder recorder) : IInteractor<ApproveMemberAccessCommand, Result>
    {
        public Task<Result> ExecuteAsync(ApproveMemberAccessCommand command, CancellationToken cancellationToken)
        {
            recorder.Approvals.Add(command);
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class RecordingRequest(Recorder recorder) : IInteractor<RequestMemberAccessCommand, Result>
    {
        public Task<Result> ExecuteAsync(RequestMemberAccessCommand command, CancellationToken cancellationToken)
        {
            recorder.Requests.Add(command);
            return Task.FromResult(Result.Success());
        }
    }
}
