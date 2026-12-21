# Requirements

- REQ-1 (event): When a pickup due reminder event is dispatched in the transaction that records the pickup reminder sent time, the Tool Library service shall enqueue one pickup due reminder integration event in the outbox.
- REQ-2 (event): When a return reminder event is dispatched in the transaction that records the return reminder sent time, the Tool Library service shall enqueue one return reminder integration event in the outbox.
- REQ-3 (ubiquitous): The Tool Library service shall carry the reservation, item, member and expiry date of the reminder in the pickup due reminder integration event and the loan, item, borrower and due date in the return reminder integration event.
- REQ-4 (unwanted): If the transaction that records a reminder sent time rolls back, then the Tool Library service shall enqueue no outbox message for that reminder.
- REQ-5 (event): When the reservation expiry process runs again after it has sent a reminder, the Tool Library service shall enqueue no further outbox message for that reminder.
- REQ-6 (ubiquitous): The Tool Library service shall register an in-transaction domain event handler that enqueues the integration event for the pickup due reminder event and one for the return reminder event.
