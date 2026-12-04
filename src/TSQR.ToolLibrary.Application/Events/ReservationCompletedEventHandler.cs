using TSQR.ToolLibrary.Domain.Events;
using TSQR.ToolLibrary.Domain.Services;

namespace TSQR.ToolLibrary.Application.Events;

public class ReservationCompletedEventHandler(IReservationRepository reservationRepository)
    : IDomainEventHandler<ReservationCompletedEvent>
{
    public async ValueTask HandleAsync(ReservationCompletedEvent domainEvent, CancellationToken cancellationToken)
    {
        var reservations = await reservationRepository.GetByItemIdAsync(domainEvent.ItemId, cancellationToken);
        var completed = reservations.FirstOrDefault(r => r.Id.Equals(domainEvent.ReservationId));
        if (completed is null)
            return;

        foreach (var reservation in new ReservationQueueService().ShiftQueueBehind(reservations, completed))
            reservationRepository.Update(reservation);
    }
}
