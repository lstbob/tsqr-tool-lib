# Requirements

- REQ-1 (ubiquitous): The Tool Library shall represent every fine amount as a Money value with a non-negative amount of at most two decimal places and a three-letter upper-case currency code, with EUR as the default currency.
- REQ-2 (event): When a loan ends after its due date with a fine above zero through a return, a not-returned mark or a lost mark, the Tool Library shall record one Accrued entry of that fine on the member's fine account in the same transaction.
- REQ-3 (event): When a fine accrues for a member who has no fine account in the active community, the Tool Library shall create a fine account in EUR for that member.
- REQ-4 (unwanted): If an Accrued entry for the same loan already exists on the fine account, then the Tool Library shall reject the second Accrued entry.
- REQ-5 (ubiquitous): The Tool Library shall compute the fine balance as the sum of the Accrued entries minus the sum of the Paid and Waived entries.
- REQ-6 (event): When a caller with the loans.manage permission records a payment for a member, the Tool Library shall add a Paid entry of that amount and lower the balance by that amount.
- REQ-7 (event): When a caller with the loans.manage permission records a waiver with a reason for a member, the Tool Library shall add a Waived entry with that amount and reason and lower the balance by that amount.
- REQ-8 (unwanted): If a payment or waiver amount is zero or less, has more than two decimal places, or is above the balance, then the Tool Library shall reject it with HTTP 400 and keep the balance unchanged.
- REQ-9 (unwanted): If a waiver has no reason or a reason longer than 500 characters, then the Tool Library shall reject it with HTTP 400.
- REQ-10 (unwanted): If a caller without the loans.manage permission records a payment or a waiver, then the Tool Library shall reject the request with HTTP 403.
- REQ-11 (state): While a member's fine balance is above 50.00, the Tool Library shall reject a new loan for that member.
- REQ-12 (event): When a payment or a waiver brings a member's fine balance to 50.00 or less, the Tool Library shall accept the member's next loan request that passes the other eligibility rules.
- REQ-13 (event): When a caller reads the fines of a member, the Tool Library shall return the member id, the balance and the currency of that member's fine account in the active community.
- REQ-14 (unwanted): If a caller without the loans.manage permission reads the fines of another member, then the Tool Library shall return HTTP 403.
- REQ-15 (unwanted): If the member does not exist in the caller's community, then the Tool Library shall return HTTP 404 for a fine read, a payment or a waiver.
- REQ-16 (ubiquitous): The Tool Library shall filter every fine account read and write by the community from the signed community_id claim.
- REQ-17 (unwanted): If the fine account row changed after it was loaded, then the Tool Library shall reject the write of the new ledger entry with a concurrency conflict.
- REQ-18 (ubiquitous): The Tool Library local init script shall create the FineAccounts and FineLedgerEntries tables with the same columns, constraints and indexes as tsqr-deploy script 34-tool-library-fine-accounts.sql.
