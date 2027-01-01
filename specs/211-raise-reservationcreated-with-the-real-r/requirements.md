# Requirements

- REQ-1 (ubiquitous): The Tool Library reservation aggregate shall create a new reservation without raising ReservationCreatedDomainEvent.
- REQ-2 (event): When a saved reservation is marked as created, the Tool Library reservation aggregate shall raise one ReservationCreatedDomainEvent that carries the reservation's database-assigned id, item id, member id, reservation date and queue position.
- REQ-3 (unwanted): If a reservation has no database-assigned id when it is marked as created, then the Tool Library reservation aggregate shall return a domain error and raise no event.
- REQ-4 (event): When a member reserves a tool, the Tool Library reserve-tool command shall dispatch a ReservationCreatedDomainEvent whose reservation id is not 0 and equals the id of the saved reservation, before it commits the transaction.
- REQ-5 (event): When the first reservation in an empty queue is created for an available item, the Tool Library reservation-created handler shall hold the item as reserved in the same transaction.
