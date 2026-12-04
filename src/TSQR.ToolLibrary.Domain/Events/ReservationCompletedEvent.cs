namespace TSQR.ToolLibrary.Domain.Events;

public record ReservationCompletedEvent(
    ReservationId ReservationId,
    InventoryItemId ItemId,
    MemberId MemberId
) : DomainEvent;
