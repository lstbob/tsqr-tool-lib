# Requirements

- REQ-1 (ubiquitous): The Tool Library domain shall not define the Location, Country, CountryId or Address types in the LocationAggregate namespace.
- REQ-2 (ubiquitous): The Tool Library domain shall keep LocationId as the value object that keys per-location tool scarcity and policy lookup.
- REQ-3 (ubiquitous): The Tool Library domain shall not define a MemberVerificationService type.
- REQ-4 (ubiquitous): The Tool Library domain shall not define the INoSqlRepository or IDocumentRepository contracts.
- REQ-5 (ubiquitous): The Tool Library domain shall expose fine calculation only through an operation that takes the late fee per day from the caller.
- REQ-6 (ubiquitous): The Tool Library domain shall require every loan creation to receive the late fee per day explicitly, with no built-in default fee.
- REQ-7 (event): When a loan that snapshotted its policy's late fee per day is ended after its due date, the Tool Library domain shall accrue a fine equal to the whole days overdue, rounded up, multiplied by that snapshotted fee.
- REQ-8 (unwanted): If fine calculation is given a negative late fee per day, then the Tool Library domain shall return a validation error.
