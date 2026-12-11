# Requirements

- REQ-1 (unwanted): If a member without the loans.manage permission renews a loan that belongs to another member, then the Tool Library service shall reject the request with a forbidden error and leave the loan unchanged.
- REQ-2 (event): When the member who borrowed a loan renews it, the Tool Library service shall extend the loan due date.
- REQ-3 (event): When a caller with the loans.manage permission renews a loan that belongs to another member, the Tool Library service shall extend the loan due date.
- REQ-4 (unwanted): If a member without the loans.manage permission returns an inventory item that another member holds, then the Tool Library service shall reject the request with a forbidden error and leave the item loaned.
- REQ-5 (event): When the member who holds an inventory item returns it, the Tool Library service shall make the item available and end the member's loan.
- REQ-6 (event): When a caller with the loans.manage permission returns an inventory item that another member holds, the Tool Library service shall make the item available and end the loan.
- REQ-7 (event): When a caller approves a member access request or verifies a member, the Tool Library service shall record the member linked to the caller's token subject as the admin, regardless of any admin id in the request body.
- REQ-8 (event): When a caller registers a tool, the Tool Library service shall record the member linked to the caller's token subject as the tool owner, regardless of any owner id in the request body.
- REQ-9 (unwanted): If a caller without a valid token requests member access, then the Tool Library service shall reject the request with an unauthorized error.
- REQ-10 (event): When a signed-in caller requests member access, the Tool Library service shall create the access request for the member linked to the caller's token subject, regardless of any member id in the request body.
- REQ-11 (unwanted): If the token subject of a caller is not linked to a member and the caller approves access, verifies a member, registers a tool or requests member access, then the Tool Library service shall reject the request with a forbidden error and change no data.
