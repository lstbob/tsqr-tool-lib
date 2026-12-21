Feature: Raise pickup and return reminders from the scheduled process manager
  The reservation expiry process reminds members a day before a reservation expires
  and a day before a loan is due. Each reminder is raised only one time.

  Background:
    Given the clock is fixed at "2026-12-20T10:00:00Z"
    And the reminder lead time is 1 day

  @unit @REQ-1
  Scenario Outline: An open reservation inside the reminder window gets a pickup reminder
    Given a <status> reservation that expires at "<expiry>" with no pickup reminder sent
    When a pickup reminder is sent at the current time
    Then the reservation records the pickup reminder as sent at "2026-12-20T10:00:00Z"
    And one pickup due reminder event is raised for the reservation with expiry "<expiry>"
    And no pickup confirmation reminder is raised

    Examples:
      | status    | expiry               |
      | Pending   | 2026-12-21T10:00:00Z |
      | Confirmed | 2026-12-20T10:00:01Z |
      | Pending   | 2026-12-21T09:00:00Z |

  @unit @REQ-2
  Scenario: A pickup reminder is not sent twice
    Given a Pending reservation that expires at "2026-12-21T09:00:00Z" with the pickup reminder sent at "2026-12-20T09:00:00Z"
    When a pickup reminder is sent at the current time
    Then a domain error for "PickupReminderSentAt" is returned
    And no domain event is raised

  @unit @REQ-3
  Scenario Outline: A pickup reminder outside the window is refused
    Given a Pending reservation that expires at "<expiry>" with no pickup reminder sent
    When a pickup reminder is sent at the current time
    Then a domain error for "ExpiryDate" is returned
    And no domain event is raised
    And the reservation has no pickup reminder sent time

    Examples:
      | expiry               |
      | 2026-12-21T10:00:01Z |
      | 2026-12-20T10:00:00Z |
      | 2026-12-19T10:00:00Z |

  @unit @REQ-4
  Scenario Outline: A reservation that is not waiting for pickup gets no pickup reminder
    Given a <status> reservation that expires at "2026-12-21T09:00:00Z" with no pickup reminder sent
    When a pickup reminder is sent at the current time
    Then a domain error for "Status" is returned
    And no domain event is raised

    Examples:
      | status    |
      | Active    |
      | Cancelled |
      | Completed |

  @unit @REQ-5
  Scenario: An active loan inside the reminder window gets a return reminder
    Given an Active loan due at "2026-12-21T09:00:00Z" with no return reminder sent
    When a return reminder is sent at the current time
    Then the loan records the return reminder as sent at "2026-12-20T10:00:00Z"
    And one return reminder event is raised for the loan, its item, its borrower and due date "2026-12-21T09:00:00Z"

  @unit @REQ-6
  Scenario: A return reminder is not sent twice
    Given an Active loan due at "2026-12-21T09:00:00Z" with the return reminder sent at "2026-12-20T09:00:00Z"
    When a return reminder is sent at the current time
    Then a domain error for "ReturnReminderSentAt" is returned
    And no domain event is raised

  @unit @REQ-7
  Scenario Outline: A return reminder outside the window is refused
    Given an Active loan due at "<due>" with no return reminder sent
    When a return reminder is sent at the current time
    Then a domain error for "DueDate" is returned
    And no domain event is raised
    And the loan has no return reminder sent time

    Examples:
      | due                  |
      | 2026-12-21T10:00:01Z |
      | 2026-12-20T10:00:00Z |
      | 2026-12-18T10:00:00Z |

  @unit @REQ-8
  Scenario Outline: A loan that is not active gets no return reminder
    Given a <status> loan due at "2026-12-21T09:00:00Z" with no return reminder sent
    When a return reminder is sent at the current time
    Then a domain error for "Status" is returned
    And no domain event is raised

    Examples:
      | status      |
      | Returned    |
      | Overdue     |
      | Lost        |
      | NotReturned |

  @unit @REQ-9 @REQ-10
  Scenario: The process sends the due reminders in each community
    Given these reservations:
      | name | community | status    | expiry               |
      | R1   | 1         | Pending   | 2026-12-21T09:00:00Z |
      | R2   | 2         | Confirmed | 2026-12-20T18:00:00Z |
      | R3   | 1         | Pending   | 2026-12-22T09:00:00Z |
      | R4   | 1         | Active    | 2026-12-21T09:00:00Z |
    And these loans:
      | name | community | status   | due                  |
      | L1   | 1         | Active   | 2026-12-21T08:00:00Z |
      | L2   | 2         | Active   | 2026-12-20T12:00:00Z |
      | L3   | 1         | Active   | 2026-12-25T08:00:00Z |
      | L4   | 1         | Returned | 2026-12-21T08:00:00Z |
    When the reservation expiry process runs
    Then pickup reminders are raised for R1 and R2 only
    And return reminders are raised for L1 and L2 only
    And each reminder is saved in its own unit of work with its own community as the current community

  @unit @REQ-11
  Scenario: A later run raises no reminder again
    Given a Pending reservation R1 in community 1 that expires at "2026-12-21T09:00:00Z"
    And an Active loan L1 in community 1 due at "2026-12-21T08:00:00Z"
    And the reservation expiry process has run
    And the clock has moved to "2026-12-20T11:00:00Z"
    When the reservation expiry process runs
    Then no pickup reminder and no return reminder is raised
    And no reservation or loan is saved

  @unit @REQ-12
  Scenario: A failed reminder does not stop the others
    Given a Pending reservation R1 in community 1 that expires at "2026-12-21T08:00:00Z"
    And a Pending reservation R2 in community 1 that expires at "2026-12-21T09:00:00Z"
    And an Active loan L1 in community 1 due at "2026-12-21T08:00:00Z"
    And saving R1 fails with a concurrency conflict
    When the reservation expiry process runs
    Then a warning is logged for the failure
    And a pickup reminder is raised for R2
    And a return reminder is raised for L1

  @unit @REQ-13
  Scenario: Another instance holds the lock
    Given a Pending reservation R1 in community 1 that expires at "2026-12-21T09:00:00Z"
    And an Active loan L1 in community 1 due at "2026-12-21T08:00:00Z"
    And the reservation expiry lock is held by another instance
    When the reservation expiry process runs
    Then the reminder queries are not called
    And no reservation or loan is loaded or saved

  @unit @REQ-14
  Scenario: The reminder lead time defaults to one day
    Given the default reservation expiry options
    And the application settings file of the Tool Library service
    When the reminder lead time is read
    Then the default reminder lead time is 1 day
    And the application settings set ReservationExpiry:ReminderLeadTime to "1.00:00:00"

  @unit @REQ-15 @REQ-18
  Scenario: The reminder sent time survives a round trip through the database
    Given an Active loan with a return reminder sent at "2026-12-20T10:00:00Z" stored in the database
    And a Pending reservation with a pickup reminder sent at "2026-12-20T10:00:00Z" stored in the database
    When the loan and the reservation are loaded by their item and saved again
    Then Loans.ReturnReminderSentAt is still "2026-12-20T10:00:00Z"
    And Reservations.PickupReminderSentAt is still "2026-12-20T10:00:00Z"

  @unit @REQ-16
  Scenario: The local init script adds the reminder columns like the deploy migration
    Given the deploy migration 36-tool-library-reminders.sql
    When the local docker init script is read
    Then it adds Reservations.PickupReminderSentAt as TIMESTAMP NULL
    And it adds Loans.ReturnReminderSentAt as TIMESTAMP NULL

  @unit @REQ-17
  Scenario: Reminder events have an in-transaction handler
    Given the domain event features are registered
    When the handlers for the reminder events are looked up
    Then a domain event handler is registered for the pickup due reminder event
    And a domain event handler is registered for the return reminder event
