namespace TSQR.ToolLibrary.Application.Reservation.Commands;

public record ExpireReservationCommand(ReservationId ReservationId, DateTime Now);

public class ExpireReservationCommandHandler(
    IReservationRepository reservationRepository,
    DomainEventOrchestrator orchestrator)
    : IInteractor<ExpireReservationCommand, Result>
{
    public async Task<Result> ExecuteAsync(ExpireReservationCommand command, CancellationToken cancellationToken)
    {
        var reservation = await reservationRepository.GetByIdAsync(command.ReservationId, cancellationToken);
        if (reservation is null)
            return new NotFoundError(nameof(command.ReservationId), "Reservation not found.");

        var expireResult = reservation.Expire(command.Now);
        if (expireResult.IsFailure)
            return expireResult.Error;

        reservationRepository.Update(reservation);

        var sameItem = await reservationRepository.GetByItemIdAsync(reservation.ItemId, cancellationToken);
        Entity[] tracked = [reservation, .. sameItem.Where(r => !r.Id.Equals(reservation.Id))];
        await orchestrator.SaveEntitiesAsync(tracked, cancellationToken);

        return Result.Success();
    }
}
