using TSQR.Common.Messaging;

namespace TSQR.ToolLibrary.Application.IntegrationEvents;

public sealed record PickupDueReminderIntegrationEvent(int ReservationId, int ItemId, int MemberId, DateTime ExpiryDate)
    : IntegrationEvent;
