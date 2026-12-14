# Requirements

- REQ-1 (event): When a caller registers a member, registers a tool, reserves a tool or loans a tool, the Tool Library service shall store the community from the tenant context of the caller as the CommunityId of the new row.
- REQ-2 (unwanted): If the access token has no valid community_id claim, then the Tool Library service shall return HTTP 403.
- REQ-3 (unwanted): If the access token has no valid community_id claim, then the Tool Library service shall write no row.
- REQ-4 (event): When a caller lists, counts or summarises tools, members, inventory items, loans, reservations, maintenance records, manufacturers or dashboard figures, the Tool Library service shall include only rows whose CommunityId equals the community of the caller.
- REQ-5 (event): When a caller reads by id a row that belongs to another community, the Tool Library service shall return HTTP 404.
- REQ-6 (unwanted): If a command targets an aggregate of another community, then the Tool Library service shall return a not-found error.
- REQ-7 (unwanted): If a command targets an aggregate of another community, then the Tool Library service shall leave the aggregate unchanged.
- REQ-8 (event): When the Tool Library service saves a maintenance record, the Tool Library service shall persist the CommunityId of the inventory item in the MaintenanceRecords row.
- REQ-9 (ubiquitous): The Tool Library service shall keep the CommunityId of an existing row unchanged on every update.
- REQ-10 (unwanted): If the member and the inventory item of a loan belong to different communities, then the Tool Library service shall reject the loan with a DomainError.
- REQ-11 (unwanted): If the member and the inventory item of a loan belong to different communities, then the Tool Library service shall write no loan.
- REQ-12 (event): When the Tool Library service resolves the member of a signed-in user, the Tool Library service shall return only a member of the community of the caller.
