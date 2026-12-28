Feature: Report a failed commit to the caller
  A failed commit is not retried. The error reaches the caller, and no data is stored from the failed transaction.

  @unit @REQ-1
  Scenario: A temporary commit error reaches the caller
    Given a unit of work with an open transaction
    And the database fails the commit with a temporary error
    When the unit of work saves its changes
    Then the same error is thrown to the caller

  @unit @REQ-2
  Scenario: A failed commit is attempted once only
    Given a unit of work with an open transaction
    And the database fails the commit with a temporary error
    When the unit of work saves its changes
    Then the commit was attempted once
    And only one database connection was created

  @unit @REQ-3
  Scenario: A failed commit releases the transaction and the connection
    Given a unit of work with an open transaction
    And the database fails the commit with a temporary error
    When the unit of work saves its changes
    Then the transaction is disposed
    And the connection is disposed

  @unit @REQ-4
  Scenario: A failed commit stores no row
    Given a unit of work that inserted a row in its transaction
    And the database session ends before the commit
    When the unit of work saves its changes
    Then the error is thrown to the caller
    And the row is not stored in the database

  @unit @REQ-5
  Scenario: Saving without an open transaction does not throw
    Given a unit of work that has opened no transaction
    When the unit of work saves its changes
    Then no error is thrown
    And no database connection was created

  @unit @REQ-5
  Scenario: Saving again after a successful commit does not throw
    Given a unit of work whose transaction was committed
    When the unit of work saves its changes again
    Then no error is thrown

  @unit @REQ-6
  Scenario: A successful commit commits once
    Given a unit of work with an open transaction
    When the unit of work saves its changes
    Then the transaction was committed once
    And the transaction is disposed
