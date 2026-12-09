# Requirements

- REQ-1 (event): When a member requests access, the Tool Library member repository shall store the access request status, the identification type and the identification reference with the member.
- REQ-2 (event): When the Tool Library member repository loads a member that has a stored access request, the Tool Library member repository shall return the member with the stored access request status and identification.
- REQ-3 (event): When an admin approves the access of a member whose pending request was stored earlier, the Tool Library shall verify the member.
- REQ-4 (event): When a client calls GET /api/members/{id} for a member that has requested access, the Tool Library shall return accessRequestStatus 1 in the member detail.
- REQ-5 (unwanted): If a loaded member has a NULL identification type or reference, then the Tool Library member repository shall return the member without an identification.
- REQ-6 (ubiquitous): The Tool Library docker init script shall define the Members columns AccessRequestStatus, IdentificationType and IdentificationReference with the constraints of tsqr-deploy infra script 32.
