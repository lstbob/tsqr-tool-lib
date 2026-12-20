namespace TSQR.ToolLibrary.Application.Reservation.Expiry;

public interface IReservationExpiryLock
{
    Task<IAsyncDisposable?> TryAcquireAsync(CancellationToken cancellationToken = default);
}
