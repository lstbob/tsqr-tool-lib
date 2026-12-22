using System.Net;
using System.Net.Http.Json;
using TSQR.Common.Authorization;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class LoanReadModelIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Loan_post_returns_201_with_the_loan_id_and_location()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 1);
        using var client = ClientFor(subject, Permissions.ToolsBorrow, Permissions.ToolsOperate);

        var response = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var loanId = await Database.ScalarAsync<int>("SELECT Id FROM Loans WHERE ItemId = @itemId", ("itemId", itemId));
        Assert.Equal(loanId, body.GetProperty("loanId").GetInt32());
        Assert.EndsWith($"/api/loans/{loanId}", response.Headers.Location!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_rejected_loan_creates_no_loan()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        using var client = ClientWith(Permissions.ToolsBorrow, Permissions.ToolsOperate);

        var response = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = int.MaxValue });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, await Database.ScalarAsync<long>("SELECT count(*) FROM Loans WHERE ItemId = @itemId", ("itemId", itemId)));
    }

    [Fact]
    public async Task Loans_list_total_counts_active_loans_of_the_community_and_ids_are_loan_ids()
    {
        await SeedLoanAsync(1);
        using var client = ClientWith(Permissions.LoansManage);

        var page = await ReadJsonAsync(await client.GetAsync("/api/loans?page=1&pageSize=5"));

        var expected = await Database.ScalarAsync<long>("SELECT count(*) FROM Loans WHERE Status = 1 AND CommunityId = 1");
        Assert.Equal(expected, page.GetProperty("totalCount").GetInt64());
        Assert.InRange(page.GetProperty("items").GetArrayLength(), 1, PageSize);
        foreach (var item in page.GetProperty("items").EnumerateArray())
        {
            var id = item.GetProperty("id").GetInt32();
            Assert.Equal(id, item.GetProperty("loanId").GetInt32());
            Assert.Equal(1, await Database.ScalarAsync<long>("SELECT count(*) FROM Loans WHERE Id = @id", ("id", id)));
        }
    }

    [Fact]
    public async Task Loans_list_page_two_returns_other_loans_than_page_one()
    {
        await SeedLoanAsync(1);
        await SeedLoanAsync(1);
        using var client = ClientWith(Permissions.LoansManage);

        var first = await ReadJsonAsync(await client.GetAsync("/api/loans?page=1&pageSize=1"));
        var second = await ReadJsonAsync(await client.GetAsync("/api/loans?page=2&pageSize=1"));

        Assert.Single(first.GetProperty("items").EnumerateArray());
        Assert.Single(second.GetProperty("items").EnumerateArray());
        Assert.NotEqual(
            first.GetProperty("items")[0].GetProperty("loanId").GetInt32(),
            second.GetProperty("items")[0].GetProperty("loanId").GetInt32());
        Assert.Equal(first.GetProperty("totalCount").GetInt64(), second.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task Loans_list_filters_by_member_tool_and_status()
    {
        var memberId = await CreateMemberAsync();
        var (toolId, _, loanId) = await SeedLoanAsync(memberId);
        var (_, _, returnedLoanId) = await SeedLoanAsync(memberId, status: 2);
        using var client = ClientWith(Permissions.LoansManage);

        var byMember = await ReadJsonAsync(await client.GetAsync($"/api/loans?memberId={memberId}&page=1&pageSize=100"));
        var byTool = await ReadJsonAsync(await client.GetAsync($"/api/loans?toolId={toolId}&page=1&pageSize=100"));
        var returned = await ReadJsonAsync(await client.GetAsync($"/api/loans?memberId={memberId}&status=2&page=1&pageSize=100"));

        Assert.Equal(new[] { loanId }, LoanIds(byMember));
        Assert.Equal(new[] { loanId }, LoanIds(byTool));
        Assert.Equal(new[] { returnedLoanId }, LoanIds(returned));
        Assert.Equal(1, returned.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task A_caller_without_loans_manage_lists_only_the_loans_of_their_member()
    {
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject);
        var otherMemberId = await CreateMemberAsync();
        var (_, _, own) = await SeedLoanAsync(memberId);
        var (_, _, other) = await SeedLoanAsync(otherMemberId);
        using var client = ClientFor(subject, Permissions.ToolsBorrow);

        var page = await ReadJsonAsync(await client.GetAsync("/api/loans?page=1&pageSize=100"));

        Assert.Equal(new[] { own }, LoanIds(page));
        Assert.DoesNotContain(other, LoanIds(page));
        Assert.Equal(1, page.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task An_unlinked_caller_without_loans_manage_gets_an_empty_page()
    {
        await SeedLoanAsync(1);
        using var client = ClientWith(Permissions.ToolsBorrow);

        var page = await ReadJsonAsync(await client.GetAsync("/api/loans?page=1&pageSize=100"));

        Assert.Empty(page.GetProperty("items").EnumerateArray());
        Assert.Equal(0, page.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task Loan_detail_returns_the_loan_for_staff_and_for_the_borrower()
    {
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject);
        var (toolId, itemId, loanId) = await SeedLoanAsync(memberId);
        using var staff = ClientWith(Permissions.LoansManage);
        using var borrower = ClientFor(subject, Permissions.ToolsBorrow);

        var asStaff = await staff.GetAsync($"/api/loans/{loanId}");
        var asBorrower = await borrower.GetAsync($"/api/loans/{loanId}");

        Assert.Equal(HttpStatusCode.OK, asStaff.StatusCode);
        Assert.Equal(HttpStatusCode.OK, asBorrower.StatusCode);
        var body = await ReadJsonAsync(asBorrower);
        Assert.Equal(loanId, body.GetProperty("loanId").GetInt32());
        Assert.Equal(loanId, body.GetProperty("id").GetInt32());
        Assert.Equal(itemId, body.GetProperty("itemId").GetInt32());
        Assert.Equal(toolId, body.GetProperty("toolId").GetInt32());
        Assert.Equal(memberId, body.GetProperty("memberId").GetInt32());
        Assert.Equal(1, body.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Loan_detail_is_not_found_for_another_member_another_community_and_an_unknown_id()
    {
        var subject = Guid.NewGuid();
        await CreateLinkedMemberAsync(subject);
        var otherMemberId = await CreateMemberAsync();
        var (_, _, loanId) = await SeedLoanAsync(otherMemberId);
        using var otherMember = ClientFor(subject, Permissions.ToolsBorrow);
        using var otherCommunity = ClientForCommunity(2, Guid.NewGuid(), Permissions.LoansManage);
        using var staff = ClientWith(Permissions.LoansManage);

        Assert.Equal(HttpStatusCode.NotFound, (await otherMember.GetAsync($"/api/loans/{loanId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherCommunity.GetAsync($"/api/loans/{loanId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await staff.GetAsync($"/api/loans/{int.MaxValue}")).StatusCode);
    }

    [Fact]
    public async Task The_borrower_renews_the_loan_by_the_id_returned_from_the_loan_post()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject);
        using var client = ClientFor(subject, Permissions.ToolsBorrow);
        var created = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = memberId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var loanId = (await ReadJsonAsync(created)).GetProperty("loanId").GetInt32();
        var dueBefore = await Database.ScalarAsync<DateTime>("SELECT DueDate FROM Loans WHERE Id = @id", ("id", loanId));

        var renewed = await client.PostAsync($"/api/loans/{loanId}/renew", null);

        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        Assert.True(await Database.ScalarAsync<DateTime>("SELECT DueDate FROM Loans WHERE Id = @id", ("id", loanId)) > dueBefore);
    }

    private static IReadOnlyList<int> LoanIds(System.Text.Json.JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("loanId").GetInt32()).ToList();

    private async Task<(int ToolId, int ItemId, int LoanId)> SeedLoanAsync(int memberId, int status = 1)
    {
        var (toolId, itemId, _) = await CreateAvailableItemAsync();
        var loanId = await Database.ScalarAsync<int>(
            @"INSERT INTO Loans (MemberId, CheckoutDate, DueDate, ItemId, Status, CommunityId)
              VALUES (@memberId, now(), now() + interval '7 days', @itemId, @status, 1) RETURNING Id",
            ("memberId", memberId),
            ("itemId", itemId),
            ("status", status));
        return (toolId, itemId, loanId);
    }
}
