using TSQR.ToolLibrary.Application.Reservation.Expiry;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;

public sealed class ExpiredReservationQueries(IDbConnectionFactory connectionFactory) : IExpiredReservationQueries
{
    public async Task<IReadOnlyCollection<ExpiredReservation>> GetDueAsync(
        DateTime now, int batchSize, CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        var rows = await connection.QueryAsync<(int Id, int CommunityId)>(
            new CommandDefinition(
                @"SELECT Id, CommunityId FROM Reservations
                  WHERE Status IN (1, 2) AND ExpiryDate <= @Now
                  ORDER BY ExpiryDate, Id
                  LIMIT @Limit",
                new { Now = now, Limit = batchSize },
                cancellationToken: cancellationToken));

        return rows
            .Select(r => new ExpiredReservation(new ReservationId(r.Id), CommunityId.Create(r.CommunityId).Value))
            .ToList();
    }
}
