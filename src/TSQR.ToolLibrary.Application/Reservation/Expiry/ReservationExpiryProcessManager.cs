using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TSQR.ToolLibrary.Application.Loan.Commands;
using TSQR.ToolLibrary.Application.Reservation.Commands;

namespace TSQR.ToolLibrary.Application.Reservation.Expiry;

public sealed class ReservationExpiryProcessManager(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IReservationExpiryLock expiryLock,
    IExpiredReservationQueries queries,
    IDueReminderQueries reminderQueries,
    ReminderSchedule schedule,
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
            await RunInScopeAsync(
                candidate.CommunityId,
                async scope =>
                {
                    var result = await scope.GetRequiredService<IInteractor<ExpireReservationCommand, Result>>()
                        .ExecuteAsync(new ExpireReservationCommand(candidate.ReservationId, now), cancellationToken);
                    if (result.IsFailure)
                        logger.LogDebug(
                            "Reservation {ReservationId} not expired: {Error}", candidate.ReservationId, result.Error);
                },
                "Failed to expire reservation {Id}.",
                candidate.ReservationId,
                cancellationToken);
        }

        var until = now + schedule.LeadTime;

        var pickups = await reminderQueries.GetPickupRemindersDueAsync(now, until, BatchSize, cancellationToken);
        foreach (var candidate in pickups)
        {
            await RunInScopeAsync(
                candidate.CommunityId,
                async scope =>
                {
                    var result = await scope.GetRequiredService<IInteractor<SendPickupReminderCommand, Result>>()
                        .ExecuteAsync(
                            new SendPickupReminderCommand(candidate.ReservationId, now, schedule.LeadTime),
                            cancellationToken);
                    if (result.IsFailure)
                        logger.LogDebug(
                            "Pickup reminder not sent for reservation {ReservationId}: {Error}",
                            candidate.ReservationId, result.Error);
                },
                "Failed to send pickup reminder for reservation {Id}.",
                candidate.ReservationId,
                cancellationToken);
        }

        var returns = await reminderQueries.GetReturnRemindersDueAsync(now, until, BatchSize, cancellationToken);
        foreach (var candidate in returns)
        {
            await RunInScopeAsync(
                candidate.CommunityId,
                async scope =>
                {
                    var result = await scope.GetRequiredService<IInteractor<SendReturnReminderCommand, Result>>()
                        .ExecuteAsync(
                            new SendReturnReminderCommand(candidate.LoanId, now, schedule.LeadTime),
                            cancellationToken);
                    if (result.IsFailure)
                        logger.LogDebug(
                            "Return reminder not sent for loan {LoanId}: {Error}", candidate.LoanId, result.Error);
                },
                "Failed to send return reminder for loan {Id}.",
                candidate.LoanId,
                cancellationToken);
        }
    }

    private async Task RunInScopeAsync(
        CommunityId communityId,
        Func<IServiceProvider, Task> action,
        string failureMessage,
        object id,
        CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            scope.ServiceProvider.GetRequiredService<BackgroundCommunityScope>().Enter(communityId);
            await action(scope.ServiceProvider);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, failureMessage, id);
        }
    }
}
