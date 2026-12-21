Feature: Write reminder integration events to the outbox
  Every pickup and return reminder is also written to the outbox as an integration event.
  The outbox message is written in the same transaction that records the reminder sent time.

  Background:
    Given the clock is fixed at "2026-12-20T10:00:00Z"
    And the reminder lead time is 1 day

  @unit @REQ-1 @REQ-3
  Scenario: A pickup reminder adds one integration event to the outbox
    Given a Pending reservation that expires at "2026-12-21T09:00:00Z" with no pickup reminder sent
    When a pickup reminder is sent at the current time
    Then the outbox holds one pickup due reminder integration event
    And the integration event names the reservation, its item, its member and expiry "2026-12-21T09:00:00Z"
    And the reservation records the pickup reminder as sent at "2026-12-20T10:00:00Z"

  @unit @REQ-2 @REQ-3
  Scenario: A return reminder adds one integration event to the outbox
    Given an Active loan due at "2026-12-21T09:00:00Z" with no return reminder sent
    When a return reminder is sent at the current time
    Then the outbox holds one return reminder integration event
    And the integration event names the loan, its item, its borrower and due date "2026-12-21T09:00:00Z"
    And the loan records the return reminder as sent at "2026-12-20T10:00:00Z"

  @unit @REQ-1 @REQ-2
  Scenario: The reservation expiry process writes one message for each due reminder
    Given a Pending reservation R1 in community 1 that expires at "2026-12-21T09:00:00Z"
    And an Active loan L1 in community 2 due at "2026-12-21T08:00:00Z"
    When the reservation expiry process runs
    Then the outbox holds one pickup due reminder integration event for R1
    And the outbox holds one return reminder integration event for L1
    And the outbox holds two messages

  @unit @REQ-4
  Scenario: A rolled-back pickup reminder leaves the outbox empty
    Given a Pending reservation that expires at "2026-12-21T09:00:00Z" with no pickup reminder sent
    And saving the reservation fails with a concurrency conflict
    When a pickup reminder is sent at the current time
    Then the outbox holds no message
    And the reservation has no pickup reminder sent time in the database

  @unit @REQ-4
  Scenario: A rolled-back return reminder leaves the outbox empty
    Given an Active loan due at "2026-12-21T09:00:00Z" with no return reminder sent
    And saving the loan fails with a concurrency conflict
    When a return reminder is sent at the current time
    Then the outbox holds no message
    And the loan has no return reminder sent time in the database

  @unit @REQ-4
  Scenario: A failure while writing the outbox message rolls back the reminder
    Given a Pending reservation that expires at "2026-12-21T09:00:00Z" with no pickup reminder sent
    And writing to the outbox fails
    When a pickup reminder is sent at the current time
    Then the unit of work is not committed
    And the reservation has no pickup reminder sent time in the database

  @unit @REQ-5
  Scenario: A later run adds no further outbox message
    Given a Pending reservation R1 in community 1 that expires at "2026-12-21T09:00:00Z"
    And an Active loan L1 in community 1 due at "2026-12-21T08:00:00Z"
    And the reservation expiry process has run
    And the clock has moved to "2026-12-20T11:00:00Z"
    When the reservation expiry process runs
    Then the outbox still holds two messages

  @unit @REQ-6
  Scenario: The reminder events have outbox handlers
    Given the domain event features are registered
    When the handlers for the reminder events are looked up
    Then an outbox handler is registered for the pickup due reminder event
    And an outbox handler is registered for the return reminder event
