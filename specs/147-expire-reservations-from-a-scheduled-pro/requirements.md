# Requirements

- REQ-1 (complex): While a reservation is Pending or Confirmed, when the reservation is expired at a time on or after its expiry date, the Tool Library service shall set the reservation to Cancelled and raise a ReservationExpiredEvent.
- REQ-2 (unwanted): If a reservation is expired at a time before its expiry date, then the Tool Library service shall return a domain error and leave the reservation status and events unchanged.
- REQ-3 (unwanted): If a reservation that is Active, Cancelled or Completed is expired, then the Tool Library service shall return a domain error and raise no event.
- REQ-4 (event): When a reservation expires, the Tool Library service shall move each open reservation of the same item with a higher queue position up by one position.
- REQ-5 (event): When a reservation that was first in the open queue expires and another Pending or Confirmed reservation waits for the same item, the Tool Library service shall send the next-in-line notice to the new first reservation only.
- REQ-6 (event): When a reservation that was first in the open queue expires and no Pending or Confirmed reservation waits for the same item, the Tool Library service shall release the hold on the inventory item.
- REQ-7 (event): When the reservation expiry process runs, the Tool Library service shall expire every Pending or Confirmed reservation in every community whose expiry date is at or before the current time of the injected TimeProvider, loading and saving one reservation per command.
- REQ-8 (event): When the reservation expiry process runs again at the same time, the Tool Library service shall change no reservation and no inventory item.
- REQ-9 (event): When the reservation expiry process expires a reservation, the Tool Library service shall load and save that reservation in a scope whose current community is the reservation's community.
- REQ-10 (unwanted): If the reservation expiry lock is held by another instance, then the Tool Library service shall skip the run without loading or changing any reservation.
- REQ-11 (unwanted): If expiring one reservation fails, then the Tool Library service shall log the failure and continue expiring the remaining due reservations.
- REQ-12 (ubiquitous): The Tool Library service shall run the reservation expiry process from a hosted background service on a PeriodicTimer driven by the registered TimeProvider at the ReservationExpiry:Interval setting, defaulting to one minute.
- REQ-13 (unwanted): If a run of the reservation expiry process throws, then the Tool Library service shall log the error and run again on the next tick.
- REQ-14 (ubiquitous): The Tool Library service shall guard the reservation expiry process with a PostgreSQL session advisory lock that refuses a second acquirer until the first releases it.
- REQ-15 (state): While a request is served over HTTP, the Tool Library service shall resolve the current community from the tenant context of the request.
