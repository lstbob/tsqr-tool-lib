namespace TSQR.ToolLibrary.Application.Reservation.Expiry;

public sealed record DuePickupReminder(ReservationId ReservationId, CommunityId CommunityId);

public sealed record DueReturnReminder(LoanId LoanId, CommunityId CommunityId);

public interface IDueReminderQueries
{
    Task<IReadOnlyCollection<DuePickupReminder>> GetPickupRemindersDueAsync(
        DateTime now, DateTime until, int batchSize, CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<DueReturnReminder>> GetReturnRemindersDueAsync(
        DateTime now, DateTime until, int batchSize, CancellationToken cancellationToken = default);
}
