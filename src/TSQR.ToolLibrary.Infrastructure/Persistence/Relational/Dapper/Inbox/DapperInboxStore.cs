using TSQR.Common.Messaging;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper.Inbox;

public sealed class DapperInboxStore(ISqlUnitOfWork uow) : IInboxStore
{
    public async Task<bool> TryBeginAsync(Guid eventId, string consumer, CancellationToken cancellationToken = default)
    {
        var rows = await uow.Connection.ExecuteAsync(
            @"INSERT INTO processed_integration_events (event_id, consumer)
              VALUES (@EventId, @Consumer)
              ON CONFLICT (event_id, consumer) DO NOTHING",
            new { EventId = eventId, Consumer = consumer });
        return rows == 1;
    }
}
