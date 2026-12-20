using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TSQR.ToolLibrary.Application.Reservation.Commands;

namespace TSQR.ToolLibrary.Application.Reservation.Expiry;

public sealed class ReservationExpiryProcessManager(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IReservationExpiryLock expiryLock,
    IExpiredReservationQueries queries,
    ILogger<ReservationExpiryProcessManager> logger) : IReservationExpiryProcessManager
{
    private const int BatchSize = 500;

    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var handle = await expiryLock.TryAcquireAsync(cancellationToken);
        if (handle is null)
        {
            logger.LogDebug("Reservation expiry skipped: lock is held by another instance.");
            return;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var due = await queries.GetDueAsync(now, BatchSize, cancellationToken);

        foreach (var candidate in due)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                scope.ServiceProvider.GetRequiredService<BackgroundCommunityScope>().Enter(candidate.CommunityId);
                var interactor = scope.ServiceProvider
                    .GetRequiredService<IInteractor<ExpireReservationCommand, Result>>();

                var result = await interactor.ExecuteAsync(
                    new ExpireReservationCommand(candidate.ReservationId, now), cancellationToken);
                if (result.IsFailure)
                    logger.LogDebug(
                        "Reservation {ReservationId} not expired: {Error}", candidate.ReservationId, result.Error);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to expire reservation {ReservationId}.", candidate.ReservationId);
            }
        }
    }
}
