# Requirements

- REQ-1 (unwanted): If a member confirms pickup of a reservation and another open reservation for the same item has a lower queue position, then the Tool Library service shall reject the confirmation with a domain error.
- REQ-2 (event): When a member confirms pickup of a Pending reservation that has no open reservation ahead of it for the same item, the Tool Library service shall set the reservation to Confirmed.
- REQ-3 (event): When a loan is created for a member who has an open reservation for the item, the Tool Library service shall set that reservation to Completed in the same transaction as the loan.
- REQ-4 (unwanted): If a member who has an open reservation that is not first in the queue loans the item, then the Tool Library service shall reject the loan with a domain error.
- REQ-5 (unwanted): If the first Confirmed or Active reservation in the queue of an item belongs to another member, then the Tool Library service shall reject the loan with the domain error "Tool is reserved by another member."
- REQ-6 (event): When a reservation is completed, the Tool Library service shall move each open reservation of the same item that has a higher queue position up by one position.
- REQ-7 (event): When a reservation is cancelled, the Tool Library service shall move each open reservation of the same item that has a higher queue position up by one position.
- REQ-8 (event): When a member reserves an item, the Tool Library service shall give the reservation a queue position one higher than the highest open queue position of that item, or position 1 if no open reservation exists.
- REQ-9 (event): When an item is returned after a loan that completed the holder's reservation, the Tool Library service shall send the next-in-line notice only to the next open reservation.
- REQ-10 (event): When a reservation is cancelled, the Tool Library service shall save only the open reservations that moved up, and no terminal reservation.
