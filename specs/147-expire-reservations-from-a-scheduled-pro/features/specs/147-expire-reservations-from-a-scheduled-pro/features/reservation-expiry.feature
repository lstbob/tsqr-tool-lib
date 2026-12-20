Feature: Expire reservations from a scheduled process manager
  A background process expires reservations after their expiry date.
  An expired reservation releases the item or hands it to the next member in the queue.
  Only one instance runs at a time, and a repeated run changes nothing.

  Background:
    Given the clock is fixed at "2026-12-20T10:00:00Z"

  @unit @REQ-1
  Scenario Outline: An open reservation past its expiry date expires
    Given a <status> reservation for an item that expires at "<expiry>"
    When the reservation is expired at the current time
    Then the reservation is Cancelled
    And a reservation expired event is raised for the reservation

    Examples:
      | status    | expiry               |
      | Pending   | 2026-12-20T10:00:00Z |
      | Pending   | 2026-12-19T09:00:00Z |
      | Confirmed | 2026-12-19T09:00:00Z |

  @unit @REQ-2
  Scenario: A reservation cannot expire before its expiry date
    Given a Pending reservation for an item that expires at "2026-12-21T10:00:00Z"
    When the reservation is expired at the current time
    Then a domain error for "ExpiryDate" is returned
    And the reservation is still Pending
    And no domain event is raised

  @unit @REQ-3
  Scenario Outline: A reservation that is not waiting for pickup cannot expire
    Given a <status> reservation for an item that expires at "2026-12-19T09:00:00Z"
    When the reservation is expired at the current time
    Then a domain error for "Status" is returned
    And the reservation is still <status>
    And no domain event is raised

    Examples:
      | status    |
      | Active    |
      | Cancelled |
      | Completed |

  @unit @REQ-4 @REQ-5
  Scenario: The first reservation expires and the queue moves up
    Given an item held as Reserved
    And the item has these reservations:
      | member | position | status  | expiry               |
      | A      | 1        | Pending | 2026-12-19T09:00:00Z |
      | B      | 2        | Pending | 2026-12-30T09:00:00Z |
      | C      | 3        | Pending | 2026-12-31T09:00:00Z |
    When the reservation expiry process runs
    Then the reservation of member A is Cancelled
    And the reservation of member B has queue position 1
    And the reservation of member C has queue position 2
    And only member B receives a next-in-line notice
    And the item is still Reserved

  @unit @REQ-6
  Scenario: The only reservation expires and the item is released
    Given an item held as Reserved
    And the item has these reservations:
      | member | position | status    | expiry               |
      | A      | 1        | Confirmed | 2026-12-19T09:00:00Z |
    When the reservation expiry process runs
    Then the reservation of member A is Cancelled
    And the item is Available

  @unit @REQ-4 @REQ-5
  Scenario: A reservation behind another expires and only the queue moves
    Given an item held as Reserved
    And the item has these reservations:
      | member | position | status  | expiry               |
      | A      | 1        | Pending | 2026-12-30T09:00:00Z |
      | B      | 2        | Pending | 2026-12-19T09:00:00Z |
      | C      | 3        | Pending | 2026-12-31T09:00:00Z |
    When the reservation expiry process runs
    Then the reservation of member B is Cancelled
    And the reservation of member A has queue position 1
    And the reservation of member C has queue position 2
    And no member receives a next-in-line notice
    And the item is still Reserved

  @unit @REQ-7
  Scenario: Only due reservations expire
    Given these reservations:
      | member | status    | expiry               |
      | A      | Pending   | 2026-12-19T09:00:00Z |
      | B      | Confirmed | 2026-12-20T10:00:00Z |
      | C      | Pending   | 2026-12-20T10:00:01Z |
      | D      | Active    | 2026-12-01T09:00:00Z |
    When the reservation expiry process runs
    Then the reservations of members A and B are Cancelled
    And the reservation of member C is still Pending
    And the reservation of member D is still Active
    And each expired reservation was saved in its own unit of work

  @unit @REQ-8
  Scenario: A second run in the same period changes nothing
    Given an item held as Reserved
    And the item has these reservations:
      | member | position | status  | expiry               |
      | A      | 1        | Pending | 2026-12-19T09:00:00Z |
      | B      | 2        | Pending | 2026-12-30T09:00:00Z |
    And the reservation expiry process has run once
    When the reservation expiry process runs again at the same time
    Then no reservation or inventory item is saved
    And the reservation of member B still has queue position 1

  @unit @REQ-9 @REQ-7
  Scenario: Reservations of different communities expire in their own community
    Given a due Pending reservation in community 1
    And a due Pending reservation in community 2
    When the reservation expiry process runs
    Then both reservations are Cancelled
    And each reservation was loaded and saved with its own community as the current community

  @unit @REQ-10
  Scenario: Another instance holds the expiry lock
    Given a due Pending reservation
    And another instance holds the reservation expiry lock
    When the reservation expiry process runs
    Then no reservation is loaded
    And the reservation is still Pending

  @unit @REQ-11
  Scenario: One failing reservation does not stop the run
    Given two due Pending reservations
    And saving the first reservation fails with a concurrency conflict
    When the reservation expiry process runs
    Then the failure is logged
    And the second reservation is Cancelled

  @unit @REQ-12
  Scenario: The background service runs once per interval on the fake clock
    Given the reservation expiry interval is 5 minutes
    And the reservation expiry background service is started
    When the fake clock advances by 5 minutes
    Then the reservation expiry process has run 1 time
    When the fake clock advances by 4 minutes
    Then the reservation expiry process has run 1 time

  @unit @REQ-12
  Scenario: The interval defaults to one minute
    Given no reservation expiry interval is configured
    When the reservation expiry options are read
    Then the reservation expiry interval is 1 minute

  @unit @REQ-13
  Scenario: A failing run does not stop the background service
    Given the reservation expiry interval is 1 minute
    And the first reservation expiry run throws an error
    And the reservation expiry background service is started
    When the fake clock advances by 2 minutes
    Then the error is logged
    And the reservation expiry process has run 2 times

  @unit @REQ-14
  Scenario: Only one instance holds the reservation expiry lock
    Given a PostgreSQL database
    And one instance holds the reservation expiry lock
    When a second instance tries to take the reservation expiry lock
    Then the second instance does not get the lock
    When the first instance releases the lock
    And the second instance tries again
    Then the second instance gets the lock

  @unit @REQ-7 @REQ-8 @REQ-14
  Scenario: A due reservation expires in PostgreSQL and a second run changes nothing
    Given a PostgreSQL database with an item held as Reserved
    And a Pending reservation at position 1 that expired yesterday
    And a Pending reservation at position 2 that expires next week
    When the reservation expiry process runs
    Then the first reservation is stored as Cancelled
    And the second reservation is stored with queue position 1
    When the reservation expiry process runs again
    Then neither reservation row changed

  @unit @REQ-15
  Scenario: HTTP requests keep reading the community from the tenant context
    Given a request scope whose tenant context is community 3
    And no background community was entered
    When the current community is resolved
    Then the current community is 3
