using TSQR.ToolLibrary.Application.Reservation.Expiry;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Repositories;

public sealed class DueReminderQueries(IDbConnectionFactory connectionFactory) : IDueReminderQueries
{
    public async Task<IReadOnlyCollection<DuePickupReminder>> GetPickupRemindersDueAsync(
        DateTime now, DateTime until, int batchSize, CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        var rows = await connection.QueryAsync<(int Id, int CommunityId)>(
            new CommandDefinition(
                @"SELECT Id, CommunityId FROM Reservations
                  WHERE Status IN (1, 2) AND PickupReminderSentAt IS NULL
                    AND ExpiryDate > @Now AND ExpiryDate <= @Until
                  ORDER BY ExpiryDate, Id
                  LIMIT @Limit",
                new { Now = now, Until = until, Limit = batchSize },
                cancellationToken: cancellationToken));

        return rows
            .Select(r => new DuePickupReminder(new ReservationId(r.Id), CommunityId.Create(r.CommunityId).Value))
            .ToList();
    }

    public async Task<IReadOnlyCollection<DueReturnReminder>> GetReturnRemindersDueAsync(
        DateTime now, DateTime until, int batchSize, CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        var rows = await connection.QueryAsync<(int Id, int CommunityId)>(
            new CommandDefinition(
                @"SELECT Id, CommunityId FROM Loans
                  WHERE Status = 1 AND ReturnReminderSentAt IS NULL
                    AND DueDate > @Now AND DueDate <= @Until
                  ORDER BY DueDate, Id
                  LIMIT @Limit",
                new { Now = now, Until = until, Limit = batchSize },
                cancellationToken: cancellationToken));

        return rows
            .Select(r => new DueReturnReminder(new LoanId(r.Id), CommunityId.Create(r.CommunityId).Value))
            .ToList();
    }
}
