using System.Net;
using System.Net.Http.Json;
using TSQR.Common.Authorization;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class FineIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task An_overdue_return_writes_one_Accrued_entry_with_the_fine_of_the_loan()
    {
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject);
        var (loanId, itemId) = await CreateOverdueLoanAsync(memberId, daysOverdue: 3, lateFeePerDay: 2.50m);
        using var client = ClientFor(subject, "tools.operate");

        var response = await client.PostAsJsonAsync("/api/tools/return", new { ItemId = itemId, ReturnedCondition = 2 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fine = await Database.ScalarAsync<decimal>("SELECT FineAccrued FROM Loans WHERE Id = @id", ("id", loanId));
        Assert.True(fine > 0);
        Assert.Equal(1, await Database.ScalarAsync<long>(
            "SELECT count(*) FROM FineLedgerEntries WHERE LoanId = @id AND Kind = 1", ("id", loanId)));
        Assert.Equal(fine, await Database.ScalarAsync<decimal>(
            "SELECT Amount FROM FineLedgerEntries WHERE LoanId = @id AND Kind = 1", ("id", loanId)));
        Assert.Equal("EUR", (await Database.ScalarAsync<string>(
            "SELECT Currency FROM FineAccounts WHERE MemberId = @id", ("id", memberId)))?.Trim());
    }

    [Fact]
    public async Task A_return_before_the_due_date_writes_no_ledger_entry()
    {
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject);
        var (loanId, itemId) = await CreateOverdueLoanAsync(memberId, daysOverdue: -3, lateFeePerDay: 2.50m);
        using var client = ClientFor(subject, "tools.operate");

        var response = await client.PostAsJsonAsync("/api/tools/return", new { ItemId = itemId, ReturnedCondition = 2 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, await Database.ScalarAsync<long>(
            "SELECT count(*) FROM FineLedgerEntries WHERE LoanId = @id", ("id", loanId)));
    }

    [Fact]
    public async Task A_member_above_the_fine_limit_cannot_borrow_until_the_balance_is_paid()
    {
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject);
        await SeedAccruedAsync(memberId, 60.00m);
        var (_, itemId, _) = await CreateAvailableItemAsync();
        using var borrower = ClientFor(subject, Permissions.ToolsBorrow);
        using var staff = ClientFor(Guid.NewGuid(), Permissions.LoansManage);

        var blocked = await borrower.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = memberId });
        var paid = await staff.PostAsJsonAsync($"/api/members/{memberId}/fines/pay", new { Amount = 60.00m });
        var allowed = await borrower.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = memberId });

        Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
        Assert.Equal(1, await Database.ScalarAsync<long>(
            @"SELECT count(*) FROM FineLedgerEntries e JOIN FineAccounts a ON a.Id = e.FineAccountId
              WHERE a.MemberId = @id AND e.Kind = 2 AND e.Amount = 60.00", ("id", memberId)));
    }

    [Fact]
    public async Task A_waiver_lowers_the_balance_that_the_read_endpoint_returns()
    {
        var memberId = await CreateMemberAsync();
        await SeedAccruedAsync(memberId, 60.00m);
        using var staff = ClientFor(Guid.NewGuid(), Permissions.LoansManage);

        var waived = await staff.PostAsJsonAsync(
            $"/api/members/{memberId}/fines/waive", new { Amount = 10.00m, Reason = "First late return" });
        var read = await staff.GetAsync($"/api/members/{memberId}/fines");

        Assert.Equal(HttpStatusCode.OK, waived.StatusCode);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var body = await ReadJsonAsync(read);
        Assert.Equal(memberId, body.GetProperty("memberId").GetInt32());
        Assert.Equal(50.00m, body.GetProperty("balance").GetDecimal());
        Assert.Equal("EUR", body.GetProperty("currency").GetString());
        Assert.Equal("First late return", await Database.ScalarAsync<string>(
            @"SELECT e.Reason FROM FineLedgerEntries e JOIN FineAccounts a ON a.Id = e.FineAccountId
              WHERE a.MemberId = @id AND e.Kind = 3", ("id", memberId)));
    }

    [Fact]
    public async Task A_member_without_a_fine_account_reads_a_zero_balance()
    {
        var memberId = await CreateMemberAsync();
        using var staff = ClientFor(Guid.NewGuid(), Permissions.LoansManage);

        var read = await staff.GetAsync($"/api/members/{memberId}/fines");

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var body = await ReadJsonAsync(read);
        Assert.Equal(0m, body.GetProperty("balance").GetDecimal());
        Assert.Equal("EUR", body.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task A_payment_above_the_balance_is_rejected_and_the_balance_is_unchanged()
    {
        var memberId = await CreateMemberAsync();
        await SeedAccruedAsync(memberId, 10.00m);
        using var staff = ClientFor(Guid.NewGuid(), Permissions.LoansManage);

        var response = await staff.PostAsJsonAsync($"/api/members/{memberId}/fines/pay", new { Amount = 10.01m });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await Database.ScalarAsync<long>(
            @"SELECT count(*) FROM FineLedgerEntries e JOIN FineAccounts a ON a.Id = e.FineAccountId
              WHERE a.MemberId = @id AND e.Kind <> 1", ("id", memberId)));
    }

    [Fact]
    public async Task A_waiver_without_a_reason_is_rejected()
    {
        var memberId = await CreateMemberAsync();
        await SeedAccruedAsync(memberId, 10.00m);
        using var staff = ClientFor(Guid.NewGuid(), Permissions.LoansManage);

        var response = await staff.PostAsJsonAsync(
            $"/api/members/{memberId}/fines/waive", new { Amount = 1.00m, Reason = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Pay_without_loans_manage_is_forbidden()
    {
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject);
        await SeedAccruedAsync(memberId, 10.00m);
        using var client = ClientFor(subject);

        var response = await client.PostAsJsonAsync($"/api/members/{memberId}/fines/pay", new { Amount = 1.00m });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await Database.ScalarAsync<long>(
            @"SELECT count(*) FROM FineLedgerEntries e JOIN FineAccounts a ON a.Id = e.FineAccountId
              WHERE a.MemberId = @id AND e.Kind <> 1", ("id", memberId)));
    }

    [Fact]
    public async Task Waive_without_loans_manage_is_forbidden()
    {
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject);
        await SeedAccruedAsync(memberId, 10.00m);
        using var client = ClientFor(subject);

        var response = await client.PostAsJsonAsync(
            $"/api/members/{memberId}/fines/waive", new { Amount = 1.00m, Reason = "Goodwill" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_member_cannot_read_the_fines_of_another_member()
    {
        var subject = Guid.NewGuid();
        await CreateLinkedMemberAsync(subject);
        var other = await CreateMemberAsync();
        using var client = ClientFor(subject);

        var response = await client.GetAsync($"/api/members/{other}/fines");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_member_reads_their_own_fine_balance()
    {
        var subject = Guid.NewGuid();
        var memberId = await CreateLinkedMemberAsync(subject);
        await SeedAccruedAsync(memberId, 12.50m);
        using var client = ClientFor(subject);

        var response = await client.GetAsync($"/api/members/{memberId}/fines");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(12.50m, (await ReadJsonAsync(response)).GetProperty("balance").GetDecimal());
    }

    [Fact]
    public async Task Pay_in_another_community_for_a_member_of_community_1_is_not_found()
    {
        var memberId = await CreateMemberAsync(communityId: 1);
        await SeedAccruedAsync(memberId, 10.00m);
        var subject = Guid.NewGuid();
        await CreateLinkedMemberAsync(subject, communityId: 2);
        using var client = ClientForCommunity(2, subject, Permissions.LoansManage);

        var response = await client.PostAsJsonAsync($"/api/members/{memberId}/fines/pay", new { Amount = 1.00m });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_fines_of_an_unknown_member_are_not_found()
    {
        using var staff = ClientFor(Guid.NewGuid(), Permissions.LoansManage);

        var response = await staff.GetAsync("/api/members/999999/fines");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task SeedAccruedAsync(int memberId, decimal amount, int communityId = 1)
    {
        var accountId = await Database.ScalarAsync<int>(
            @"INSERT INTO FineAccounts (MemberId, CommunityId, Currency)
              VALUES (@memberId, @communityId, 'EUR') RETURNING Id",
            ("memberId", memberId),
            ("communityId", communityId));
        await Database.ExecuteAsync(
            @"INSERT INTO FineLedgerEntries (FineAccountId, Kind, Amount, Reason, RecordedAt)
              VALUES (@accountId, 1, @amount, 'Seeded fine', now())",
            ("accountId", accountId),
            ("amount", amount));
    }

    private async Task<(int LoanId, int ItemId)> CreateOverdueLoanAsync(int memberId, int daysOverdue, decimal lateFeePerDay)
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        await Database.ExecuteAsync(
            "UPDATE InventoryItems SET Status = 3, CurrentHolderId = @memberId, LastBorrowedDate = now() WHERE Id = @itemId",
            ("memberId", memberId),
            ("itemId", itemId));
        var loanId = await Database.ScalarAsync<int>(
            @"INSERT INTO Loans (MemberId, CheckoutDate, DueDate, ItemId, Status, LateFeePerDay)
              VALUES (@memberId, now() - interval '10 days', now() - make_interval(days => @daysOverdue), @itemId, 1, @fee)
              RETURNING Id",
            ("memberId", memberId),
            ("daysOverdue", daysOverdue),
            ("itemId", itemId),
            ("fee", lateFeePerDay));
        return (loanId, itemId);
    }
}
