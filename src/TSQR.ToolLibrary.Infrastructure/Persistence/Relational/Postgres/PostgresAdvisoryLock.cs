using TSQR.ToolLibrary.Application.Reservation.Expiry;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Postgres;

public sealed class PostgresAdvisoryLock(IDbConnectionFactory connectionFactory) : IReservationExpiryLock
{
    private const long ReservationExpiryKey = 7_147_072_001L;

    public async Task<IAsyncDisposable?> TryAcquireAsync(CancellationToken cancellationToken = default)
    {
        var connection = (NpgsqlConnection)connectionFactory.CreateConnection();
        try
        {
            await connection.OpenAsync(cancellationToken);
            var acquired = await connection.ExecuteScalarAsync<bool>(
                new CommandDefinition(
                    "SELECT pg_try_advisory_lock(@Key)",
                    new { Key = ReservationExpiryKey },
                    cancellationToken: cancellationToken));
            if (acquired)
                return new Handle(connection);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        await connection.DisposeAsync();
        return null;
    }

    private sealed class Handle(NpgsqlConnection connection) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await connection.ExecuteScalarAsync<bool>(
                    "SELECT pg_advisory_unlock(@Key)", new { Key = ReservationExpiryKey });
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }
}
