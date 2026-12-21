namespace TSQR.ToolLibrary.Application.Reservation.Commands;

public record SendPickupReminderCommand(ReservationId ReservationId, DateTime Now, TimeSpan LeadTime);

public class SendPickupReminderCommandHandler(
    IReservationRepository reservationRepository,
    DomainEventOrchestrator orchestrator)
    : IInteractor<SendPickupReminderCommand, Result>
{
    public async Task<Result> ExecuteAsync(SendPickupReminderCommand command, CancellationToken cancellationToken)
    {
        var reservation = await reservationRepository.GetByIdAsync(command.ReservationId, cancellationToken);
        if (reservation is null)
            return new NotFoundError(nameof(command.ReservationId), "Reservation not found.");

        var result = reservation.RemindPickup(command.Now, command.LeadTime);
        if (result.IsFailure)
            return result.Error;

        reservationRepository.Update(reservation);
        await orchestrator.SaveEntitiesAsync(reservation, cancellationToken);

        return Result.Success();
    }
}
