# Requirements

- REQ-1 (event): When a caller requests the tool list without paging parameters, the Tool Library service shall return the first page with 20 tools.
- REQ-2 (event): When a caller requests page 2 of the tool list with a page size of 5, the Tool Library service shall return page 2 with 5 tools.
- REQ-3 (unwanted): If the page of a tool list request is below 1 or the page size is outside the range 1 to 100, then the Tool Library service shall respond with status 400.
- REQ-4 (event): When a caller requests the manufacturers, the Tool Library service shall return the list of manufacturers with DeWalt in it.
- REQ-5 (event): When a caller reads a tool by its id, the Tool Library service shall return the model, the manufacturer and the type of the tool.
- REQ-6 (unwanted): If a caller reads a tool id that does not exist, then the Tool Library service shall respond with status 404.
- REQ-7 (event): When a caller requests the tool statistics, the Tool Library service shall return the tool counts by type and by scarcity level.
- REQ-8 (event): When a signed-in member reserves an inventory item that has no other reservation, the Tool Library service shall create a pending reservation for that member at queue position 1.
- REQ-9 (unwanted): If a caller who is not signed in reserves an inventory item, then the Tool Library service shall respond with status 401.
- REQ-10 (unwanted): If a signed-in caller reserves an inventory item that does not exist, then the Tool Library service shall respond with status 404.
- REQ-11 (event): When a signed-in member loans an available inventory item to the member's own account, the Tool Library service shall mark the item as loaned with that member as the holder.
- REQ-12 (unwanted): If a loan names a member that does not exist, then the Tool Library service shall respond with status 404.
