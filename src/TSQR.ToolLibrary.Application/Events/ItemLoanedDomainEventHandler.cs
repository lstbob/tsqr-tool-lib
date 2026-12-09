using TSQR.ToolLibrary.Domain.Events;
using TSQR.ToolLibrary.Domain.Services;

namespace TSQR.ToolLibrary.Application.Events;

public class ItemLoanedDomainEventHandler(IReservationRepository reservationRepository)
    : IDomainEventHandler<ItemLoanedDomainEvent>
{
    public async ValueTask HandleAsync(ItemLoanedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        var reservations = await reservationRepository.GetByItemIdAsync(domainEvent.ItemId, cancellationToken);
        var reservation = new ReservationQueueService()
            .GetOpenQueue(reservations)
            .FirstOrDefault(r => r.MemberId == domainEvent.BorrowerId);
        if (reservation is null)
            return;

        var result = reservation.CompleteOnLoan();
        if (result.IsFailure)
            throw new InvalidOperationException($"Failed to complete reservation {reservation.Id}: {result.Error}");

        reservationRepository.Update(reservation);
    }
}
