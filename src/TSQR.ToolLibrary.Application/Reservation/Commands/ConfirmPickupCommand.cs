using ReservationAgg = TSQR.ToolLibrary.Domain.Aggregates.ReservationAggregate.Reservation;

using TSQR.ToolLibrary.Domain.Services;

namespace TSQR.ToolLibrary.Application.Reservation.Commands;

public record ConfirmPickupCommand(
    ReservationId ReservationId,
    MemberId? ActorMemberId = null,
    bool CanManageAny = false);

public class ConfirmPickupCommandHandler(
    IReservationRepository reservationRepository,
    DomainEventOrchestrator orchestrator)
    : IInteractor<ConfirmPickupCommand, Result>
{
    public async Task<Result> ExecuteAsync(ConfirmPickupCommand command, CancellationToken cancellationToken)
    {
        var reservation = await reservationRepository.GetByIdAsync(command.ReservationId, cancellationToken);
        if (reservation is null)
            return new NotFoundError(nameof(command.ReservationId), "Reservation not found.");

        var accessResult = AccessGuard.EnsureOwns(
            reservation.MemberId,
            command.ActorMemberId,
            command.CanManageAny,
            "reservation");
        if (accessResult.IsFailure)
            return accessResult.Error;

        var reservations = await reservationRepository.GetByItemIdAsync(reservation.ItemId, cancellationToken);
        var queueResult = new ReservationQueueService().EnsureNextInLine(reservation, reservations);
        if (queueResult.IsFailure)
            return queueResult.Error;

        var confirmResult = reservation.ConfirmPickup();
        if (confirmResult.IsFailure)
            return confirmResult.Error;

        reservationRepository.Update(reservation);
        await orchestrator.SaveEntitiesAsync(reservation, cancellationToken);

        return Result.Success();
    }
}
