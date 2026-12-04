# Requirements

- REQ-1 (event): When an inventory item is returned, the Tool Library service shall end the active loan of that item within the transaction of the return.
- REQ-2 (event): When an inventory item is returned after the due date of its active loan, the Tool Library service shall record a fine equal to the whole days overdue, rounded up, multiplied by the late fee per day stored on that loan.
- REQ-3 (event): When an inventory item is returned on or before the due date of its active loan, the Tool Library service shall record the loan as Returned with a fine of zero.
- REQ-4 (event): When an inventory item is returned, the Tool Library service shall allow the member who held it to loan the same item again.
- REQ-5 (event): When an active loan is marked as not returned, the Tool Library service shall set the loan status to NotReturned.
- REQ-6 (event): When an active loan is marked as not returned after its due date, the Tool Library service shall record a fine calculated from the late fee per day stored on that loan.
- REQ-7 (event): When an active loan is marked as not returned on or before its due date, the Tool Library service shall record a fine of zero.
- REQ-8 (unwanted): If an inventory item is returned and it has no active loan, then the Tool Library service shall complete the return without error.
- REQ-9 (unwanted): If a loan that is not active is marked as not returned, then the Tool Library service shall reject the request with a domain error and leave the loan unchanged.
- REQ-10 (event): When an inventory item is returned, the Tool Library service shall record the return time as the returned date of the ended loan.
