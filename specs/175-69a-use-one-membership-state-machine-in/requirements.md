# Requirements

- REQ-1 (ubiquitous): The Member aggregate shall hold exactly one membership state out of Applicant, Verified, Active, Suspended and Banned.
- REQ-2 (event): When an administrator verifies an Applicant member, the Member aggregate shall move the member to Verified and raise one MemberVerifiedEvent.
- REQ-3 (event): When a Verified member is activated, the Member aggregate shall move the member to Active.
- REQ-4 (event): When an Active member is suspended, the Member aggregate shall move the member to Suspended.
- REQ-5 (event): When a Suspended member is reinstated, the Member aggregate shall move the member to Active.
- REQ-6 (event): When a member that is not Banned is banned, the Member aggregate shall move the member to Banned.
- REQ-7 (unwanted): If a transition is requested that the current membership state does not allow, then the Member aggregate shall return a DomainError and leave the member unchanged.
- REQ-8 (state): While a member is Banned, the Member aggregate shall return a DomainError for every transition request, including suspend, reinstate, verify, activate, ban and the access request methods.
- REQ-9 (unwanted): If a member is not Active, then the Member aggregate shall refuse the borrowing eligibility check with a DomainError.
- REQ-10 (event): When a pending access request is approved for an Applicant member, the Member aggregate shall move the member to Active with the access request status Approved.
- REQ-11 (event): When a member is loaded from the Status, IsVerified and AccessRequestStatus columns, the Member aggregate shall derive the membership state from those columns.
- REQ-12 (unwanted): If the loaded columns are not a valid combination, then the Member aggregate shall derive the state with the fewest rights and never derive Active unless Status is Active and IsVerified is true.
- REQ-13 (event): When a member is saved, the Member aggregate shall provide the Status and IsVerified column values that match its membership state.
- REQ-14 (ubiquitous): The Member aggregate shall keep FirstName, MiddleName, LastName, Age, Address, Email and PhoneNumber unchanged by every transition.
- REQ-15 (unwanted): If a member is created with the status Suspended, then the Member aggregate shall return a ValidationError.
