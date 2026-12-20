# Requirements

- REQ-1 (unwanted): If a caller without the tools.borrow permission loans a tool, then the Tool Library service shall reject the request with a forbidden error and create no loan.
- REQ-2 (event): When a caller with the tools.borrow permission and without the tools.operate permission loans a tool for their own member, the Tool Library service shall create the loan.
- REQ-3 (unwanted): If a caller with the tools.borrow permission and without the tools.operate permission loans a tool for another member, then the Tool Library service shall reject the request with a forbidden error and create no loan.
- REQ-4 (event): When a caller with the tools.borrow and tools.operate permissions loans a tool for another member, the Tool Library service shall create the loan.
- REQ-5 (unwanted): If a caller with the tools.borrow and members.manage permissions and without the tools.operate permission loans a tool for another member, then the Tool Library service shall reject the request with a forbidden error and create no loan.
