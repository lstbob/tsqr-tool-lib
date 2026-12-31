# Requirements

- REQ-1 (ubiquitous): The Tool Library service shall define the Member aggregate without a first name, middle name, last name, age or address property.
- REQ-2 (ubiquitous): The Tool Library service shall return the member name only as fullName, without firstName, middleName, lastName, age or address, in the member list and member detail responses.
- REQ-3 (ubiquitous): The Tool Library service shall define the register member request with first, middle and last name, email, phone number, status and membership fields, and with no age or address field.
- REQ-4 (event): When staff register a member, the Tool Library service shall write the typed first, middle and last name, trimmed and joined with one space without empty parts, to MemberNames in the same transaction as the Members row.
- REQ-5 (unwanted): If the first name or the last name of a registration is empty, then the Tool Library service shall return a ValidationError and write neither a Members row nor a MemberNames row.
- REQ-6 (state): While a member has no linked account name and has a typed name in MemberNames, the Tool Library service shall show the typed name as the member name in the member list and the member detail.
- REQ-7 (state): While a member has a linked account and identity sent a name for that account, the Tool Library service shall show the name from identity as the member name.
- REQ-8 (event): When a member is inserted, the Tool Library service shall omit the columns FirstName, MiddleName, LastName, Age and Address from the insert statement so that the column defaults apply.
- REQ-9 (event): When a member is updated, the Tool Library service shall omit the columns FirstName, MiddleName, LastName, Age and Address from the update statement so that their stored values stay unchanged.
- REQ-10 (unwanted): If the email address of a new member is not a valid email address, then the Tool Library service shall return a ValidationError and reject the registration with HTTP 400.
- REQ-11 (unwanted): If the phone number of a new member is not a valid phone number, then the Tool Library service shall return a ValidationError and reject the registration with HTTP 400.
- REQ-12 (event): When a member is rehydrated from the database, the Tool Library service shall load the email address and phone number without validation so that existing rows still load.
- REQ-13 (ubiquitous): The Tool Library service shall require an IMemberNameWriter as a non-nullable dependency of the register member command handler.
- REQ-14 (ubiquitous): The Tool Library service shall define ISqlUnitOfWork.RollbackAsync without a default body so that each implementation defines it.
- REQ-15 (ubiquitous): The Tool Library service shall define defaults on the Members columns FirstName, MiddleName, LastName, Age and Address in the docker init script, idempotently.
- REQ-16 (unwanted): If no IMemberNameWriter is registered, then the Tool Library service shall fail when the host starts.
