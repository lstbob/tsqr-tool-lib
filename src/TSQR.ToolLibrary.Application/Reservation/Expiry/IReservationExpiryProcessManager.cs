namespace TSQR.ToolLibrary.Application.Reservation.Expiry;

public interface IReservationExpiryProcessManager
{
    Task RunOnceAsync(CancellationToken cancellationToken);
}
