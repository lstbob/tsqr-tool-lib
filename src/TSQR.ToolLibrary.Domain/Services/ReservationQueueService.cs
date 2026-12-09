namespace TSQR.ToolLibrary.Domain.Services;

public class ReservationQueueService
{
    public IReadOnlyList<Reservation> GetOpenQueue(IReadOnlyCollection<Reservation> reservations)
    {
        return reservations
            .Where(r => r.IsOpen)
            .OrderBy(r => r.QueuePosition)
            .ThenBy(r => r.ReservationDate)
            .ToList();
    }

    public int CalculateNextQueuePosition(IReadOnlyCollection<Reservation> reservations)
    {
        return reservations.Where(r => r.IsOpen).Select(r => r.QueuePosition).DefaultIfEmpty(0).Max() + 1;
    }

    public Result EnsureNextInLine(Reservation reservation, IReadOnlyCollection<Reservation> reservations)
    {
        if (!reservation.IsOpen)
            return Result.Success();

        var isBehindAnother = reservations.Any(r =>
            r.IsOpen
            && !r.Id.Equals(reservation.Id)
            && (r.QueuePosition < reservation.QueuePosition
                || (r.QueuePosition == reservation.QueuePosition && r.ReservationDate < reservation.ReservationDate)));

        return isBehindAnother
            ? new DomainError(nameof(Reservation.QueuePosition), "Another member is ahead in the reservation queue.")
            : Result.Success();
    }

    public Reservation? GetNextInLine(IReadOnlyCollection<Reservation> activeReservations)
    {
        return activeReservations
            .Where(r => r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed)
            .OrderBy(r => r.QueuePosition)
            .ThenBy(r => r.ReservationDate)
            .FirstOrDefault();
    }

    public IReadOnlyCollection<Reservation> ShiftQueueBehind(
        IReadOnlyCollection<Reservation> reservations,
        Reservation leaving)
    {
        var moved = reservations
            .Where(r => r.IsOpen && r.QueuePosition > leaving.QueuePosition)
            .ToList();

        foreach (var reservation in moved)
            reservation.MoveUpInQueue();

        return moved;
    }

    public IReadOnlyCollection<Reservation> ShiftQueueAfterCancellation(
        IReadOnlyCollection<Reservation> activeReservations,
        Reservation cancelledReservation)
    {
        ShiftQueueBehind(activeReservations, cancelledReservation);
        return activeReservations;
    }
}
