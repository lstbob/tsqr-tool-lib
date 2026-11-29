# Requirements

- REQ-1 (event): When a caller with the permission `tools.manage` posts a valid tool to `/api/tools/register`, the Tool Library API shall store the tool and an inventory item for the owner in PostgreSQL.
- REQ-2 (event): When a caller requests `/api/tools` with `page=1` and `pageSize=5`, the Tool Library API shall return at most 5 tools and the total count of the stored tools.
- REQ-3 (event): When a caller with the permission `members.register` posts a valid member to `/api/members/register`, the Tool Library API shall store the member in PostgreSQL.
- REQ-4 (event): When a caller requests `/api/members` with `page=1` and `pageSize=5`, the Tool Library API shall return at most 5 members and the total count of the stored members.
- REQ-5 (event): When a caller with the permission `tools.operate` loans an available item to the member that the token identifies, the Tool Library API shall store an active loan for the item and the member.
- REQ-6 (event): When a caller requests `/api/loans` with `page=1` and `pageSize=5`, the Tool Library API shall return at most 5 loaned items and the total count of the loaned items.
- REQ-7 (event): When a caller with the permission `reservations.self-service` creates a reservation for the member that the token identifies, the Tool Library API shall store the reservation in PostgreSQL.
- REQ-8 (event): When a caller requests `/api/reservations` with `page=1` and `pageSize=5`, the Tool Library API shall return at most 5 reservations and the total count of the stored reservations.
- REQ-9 (event): When a caller with the permission `tools.operate` marks an available item for repair, the Tool Library API shall store an open maintenance record for the item.
- REQ-10 (event): When a caller requests `/api/maintenance` with `page=1` and `pageSize=5`, the Tool Library API shall return at most 5 maintenance records and the total count of the stored records.
- REQ-11 (unwanted): If the stored row version of a tool changed after the Tool Library API read the tool, then the Tool Library API shall respond with HTTP 409.
- REQ-12 (unwanted): If the caller does not have the permission that an endpoint needs, then the Tool Library API shall respond with HTTP 403.
- REQ-13 (unwanted): If a caller without the permission `members.manage` loans a tool for another member, then the Tool Library API shall respond with HTTP 403.
- REQ-14 (unwanted): If the request has no bearer token or a token that an unknown key signed, then the Tool Library API shall respond with HTTP 401.
- REQ-15 (event): When the Tool Library API starts on a PostgreSQL 16 container that the tool-library init scripts prepared, the Tool Library API shall report ready on `/api/health/ready`.
