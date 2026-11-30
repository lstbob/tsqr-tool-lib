using System.Net;
using System.Net.Http.Json;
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
    public Task List_reservations_returns_one_page_and_total_count() =>
        AssertPageAsync("/api/reservations", "SELECT count(*) FROM Reservations");
}
