namespace TSQR.ToolLibrary.Domain.Events;

public record ReservationExpiredEvent(
    ReservationId ReservationId,
    InventoryItemId ItemId,
    MemberId MemberId,
    DateTime ExpiryDate
) : DomainEvent;
