using TSQR.Common.Messaging;
using TSQR.ToolLibrary.Application.IntegrationEvents.Inbound;

namespace TSQR.ToolLibrary.Application.Member.Names;

public sealed class UserRegisteredHandler(IUserNameStore store) : IIntegrationEventHandler<UserRegistered>
{
    public Task HandleAsync(UserRegistered integrationEvent, CancellationToken cancellationToken)
    {
        if (integrationEvent.UserId == Guid.Empty)
            return Task.CompletedTask;

        return store.AddIfAbsentAsync(
            integrationEvent.UserId,
            (integrationEvent.FullName ?? "").Trim(),
            cancellationToken);
    }
}
