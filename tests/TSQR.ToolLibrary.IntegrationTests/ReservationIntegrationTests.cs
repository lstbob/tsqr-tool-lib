using System.Net;
using System.Net.Http.Json;
using TSQR.Common.Authorization;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class ReservationIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Create_reservation_persists_reservation()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject = Guid.NewGuid();
        await LinkMemberAsync(subject, 1);
        using var client = ClientFor(subject, "reservations.self-service");

        var response = await client.PostAsJsonAsync(
            "/api/reservations/create",
            new { ItemId = itemId, MemberId = 1, ReservationDate = DateTime.UtcNow.AddDays(1) });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var queuePosition = await Database.ScalarAsync<int?>(
            "SELECT QueuePosition FROM Reservations WHERE ItemId = @itemId AND MemberId = 1",
            ("itemId", itemId));
        Assert.Equal(1, queuePosition);
    }

    [Fact]
    public async Task Loan_completes_the_reservation_of_the_borrower_and_moves_the_queue_up()
    {
        var (_, itemId, _) = await CreateAvailableItemAsync();
        var subject1 = Guid.NewGuid();
        var subject2 = Guid.NewGuid();
        await LinkMemberAsync(subject1, 1);
        await LinkMemberAsync(subject2, 2);
        using var client = ClientFor(subject1, Permissions.ToolsBorrow, Permissions.ToolsOperate, Permissions.ReservationsSelfService, Permissions.ReservationsComplete);
        using var client2 = ClientFor(subject2, Permissions.ReservationsSelfService);

        var first = await client.PostAsJsonAsync(
            "/api/reservations/create",
            new { ItemId = itemId, MemberId = 1, ReservationDate = DateTime.UtcNow.AddDays(1) });
        var second = await client2.PostAsJsonAsync(
            "/api/reservations/create",
            new { ItemId = itemId, MemberId = 2, ReservationDate = DateTime.UtcNow.AddDays(1) });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var loan = await client.PostAsJsonAsync("/api/tools/loan", new { ItemId = itemId, MemberId = 1 });

        Assert.Equal(HttpStatusCode.Created, loan.StatusCode);
        var firstStatus = await Database.ScalarAsync<int>(
            "SELECT Status FROM Reservations WHERE ItemId = @itemId AND MemberId = 1",
            ("itemId", itemId));
        var secondPosition = await Database.ScalarAsync<int>(
            "SELECT QueuePosition FROM Reservations WHERE ItemId = @itemId AND MemberId = 2",
            ("itemId", itemId));
        Assert.Equal(5, firstStatus);
        Assert.Equal(1, secondPosition);
    }

    [Fact]
    public Task List_reservations_returns_one_page_and_total_count() =>
        AssertPageAsync("/api/reservations", "SELECT count(*) FROM Reservations WHERE CommunityId = 1");
}
