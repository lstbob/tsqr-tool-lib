using TSQR.Common.Messaging;
using TSQR.ToolLibrary.Application.IntegrationEvents;

namespace TSQR.ToolLibrary.Application.Events;

public sealed class PickupDueReminderOutboxHandler(ICrossDomainEventBus bus)
    : IDomainEventHandler<PickupDueReminderEvent>
{
    public async ValueTask HandleAsync(PickupDueReminderEvent domainEvent, CancellationToken cancellationToken) =>
        await bus.PublishAsync(
            new PickupDueReminderIntegrationEvent(
                domainEvent.ReservationId.Value,
                domainEvent.ItemId.Value,
                domainEvent.MemberId.Value,
                domainEvent.ExpiryDate)
            {
                CommunityId = domainEvent.CommunityId,
            },
            cancellationToken);
}
