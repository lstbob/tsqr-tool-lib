namespace TSQR.ToolLibrary.Application.Reservation.Expiry;

public sealed record ExpiredReservation(ReservationId ReservationId, CommunityId CommunityId);

public interface IExpiredReservationQueries
{
    Task<IReadOnlyCollection<ExpiredReservation>> GetDueAsync(
        DateTime now, int batchSize, CancellationToken cancellationToken = default);
}
