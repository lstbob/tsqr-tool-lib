using TSQR.Common.Messaging;

namespace TSQR.ToolLibrary.Application.IntegrationEvents;

[IntegrationEventName("tool-library.pickup-due-reminder")]
public sealed record PickupDueReminderIntegrationEvent(int ReservationId, int ItemId, int MemberId, DateTime ExpiryDate)
    : IntegrationEvent;
