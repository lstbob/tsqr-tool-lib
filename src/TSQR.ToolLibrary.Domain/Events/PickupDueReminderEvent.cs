namespace TSQR.ToolLibrary.Domain.Events;

public record PickupDueReminderEvent(ReservationId ReservationId, InventoryItemId ItemId, MemberId MemberId, DateTime ExpiryDate, int CommunityId) : DomainEvent;
