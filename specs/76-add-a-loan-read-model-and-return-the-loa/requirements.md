# Requirements

- REQ-1 (event): When a caller loans a tool and the loan is created, the Tool Library service shall respond with HTTP 201 Created and a JSON body whose loanId is the id of the new loan.
- REQ-2 (event): When a caller loans a tool and the loan is created, the Tool Library service shall set the Location header to /api/loans/{loanId} of the new loan.
- REQ-3 (unwanted): If a loan request is rejected, then the Tool Library service shall respond with the same 400, 403 or 404 error as before and create no loan.
- REQ-4 (ubiquitous): The Tool Library service shall build the loans list from the Loans table and return for each loan its loan id, inventory item id, tool id, member id, checkout date, due date and loan status.
- REQ-5 (ubiquitous): The Tool Library service shall page the loans list in the database by the requested page and page size and report the total number of matching loans.
- REQ-6 (event): When a caller lists loans without a status filter, the Tool Library service shall return only active loans.
- REQ-7 (event): When a caller lists loans with a status, member or tool filter, the Tool Library service shall return only loans that match every given filter.
- REQ-8 (ubiquitous): The Tool Library service shall return only loans of the caller's community from the loans list and the loan detail.
- REQ-9 (state): While the caller does not have the loans.manage permission, the Tool Library service shall return only loans of the member linked to the caller.
- REQ-10 (unwanted): If a caller without the loans.manage permission is not linked to a member, then the Tool Library service shall return an empty loans page.
- REQ-11 (event): When a caller reads a loan by its loan id, the Tool Library service shall return that loan.
- REQ-12 (unwanted): If a requested loan id does not exist, belongs to another community, or belongs to another member while the caller lacks the loans.manage permission, then the Tool Library service shall respond with HTTP 404.
- REQ-13 (event): When the borrower renews a loan by the loan id that the loan request returned, the Tool Library service shall extend the loan due date.
