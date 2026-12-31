using TSQR.Common.Messaging;
using TSQR.ToolLibrary.Application.IntegrationEvents.Inbound;

namespace TSQR.ToolLibrary.Application.Member.Names;

public sealed class UserNameChangedHandler(IUserNameStore store) : IIntegrationEventHandler<UserNameChanged>
{
    public Task HandleAsync(UserNameChanged integrationEvent, CancellationToken cancellationToken)
    {
        if (integrationEvent.UserId == Guid.Empty)
            return Task.CompletedTask;

        return store.UpsertIfNewerAsync(
            integrationEvent.UserId,
            (integrationEvent.FullName ?? "").Trim(),
            integrationEvent.NameVersion,
            cancellationToken);
    }
}
