Feature: Actor identity comes from the token
  The Tool Library service takes the acting member from the signed-in caller's token subject, never from the request body,
  and only the holder of a loan, or staff with the loans.manage permission, can renew or return it.

  @unit @REQ-1
  Scenario: A member cannot renew another member's loan
    Given member 7 has an active loan
    When member 8, who has no loans.manage permission, renews that loan
    Then the renewal is rejected with a forbidden error
    And the loan due date and renewal count are unchanged
    And nothing is saved

  @unit @REQ-2
  Scenario: The borrower renews their own loan
    Given member 7 has an active loan
    When member 7 renews that loan
    Then the loan due date is extended
    And the renewal count is 1

  @unit @REQ-3
  Scenario: Staff with loans.manage renew another member's loan
    Given member 7 has an active loan
    When member 8, who has the loans.manage permission, renews that loan
    Then the loan due date is extended

  @unit @REQ-4
  Scenario: A member cannot return an item another member holds
    Given member 7 holds an inventory item
    When member 8, who has no loans.manage permission, returns that item
    Then the return is rejected with a forbidden error
    And the item is still held by member 7
    And nothing is saved

  @unit @REQ-5
  Scenario: The holder returns their own item
    Given member 7 holds an inventory item
    When member 7 returns that item
    Then the item becomes available
    And the item has no holder

  @unit @REQ-6
  Scenario: Staff with loans.manage return an item another member holds
    Given member 7 holds an inventory item
    When member 8, who has the loans.manage permission, returns that item
    Then the item becomes available
