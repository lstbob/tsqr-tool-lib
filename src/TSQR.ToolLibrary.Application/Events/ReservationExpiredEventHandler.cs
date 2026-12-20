namespace TSQR.ToolLibrary.Application.Events;

public class ReservationExpiredEventHandler(
    IReservationRepository reservationRepository,
    IRepository<InventoryItem, InventoryItemId> inventoryRepository)
    : IDomainEventHandler<ReservationExpiredEvent>
{
    public async ValueTask HandleAsync(
        ReservationExpiredEvent domainEvent,
        CancellationToken cancellationToken)
    {
        var item = await inventoryRepository.GetByIdAsync(domainEvent.ItemId, cancellationToken);
        if (item is null)
            return;

        var allReservations = await reservationRepository.GetByItemIdAsync(
            domainEvent.ItemId, cancellationToken);

        var expired = allReservations.FirstOrDefault(r => r.Id == domainEvent.ReservationId);
        if (expired is null)
            return;

        var wasFirstInLine = !allReservations.Any(r => r.IsOpen && r.QueuePosition < expired.QueuePosition);

        var queueService = new ReservationQueueService();
        foreach (var reservation in queueService.ShiftQueueBehind(allReservations, expired))
            reservationRepository.Update(reservation);

        if (!wasFirstInLine)
            return;

        var nextInLine = queueService.GetNextInLine(allReservations);
        if (nextInLine is null)
        {
            if (item.ReleaseHold().IsSuccess)
                inventoryRepository.Update(item);
            return;
        }

        nextInLine.NotifyNextInLine("A prior reservation expired. The tool is now available for you.");
        reservationRepository.Update(nextInLine);
    }
}
