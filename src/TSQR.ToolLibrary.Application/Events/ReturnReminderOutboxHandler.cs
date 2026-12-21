using TSQR.Common.Messaging;
using TSQR.ToolLibrary.Application.IntegrationEvents;

namespace TSQR.ToolLibrary.Application.Events;

public sealed class ReturnReminderOutboxHandler(ICrossDomainEventBus bus)
    : IDomainEventHandler<ReturnReminderEvent>
{
    public async ValueTask HandleAsync(ReturnReminderEvent domainEvent, CancellationToken cancellationToken) =>
        await bus.PublishAsync(
            new ReturnReminderIntegrationEvent(
                domainEvent.LoanId.Value,
                domainEvent.ItemId.Value,
                domainEvent.BorrowerId.Value,
                domainEvent.DueDate)
            {
                CommunityId = domainEvent.CommunityId,
            },
            cancellationToken);
}
