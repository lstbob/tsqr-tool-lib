@e2e
Feature: Regular members borrow tools with the tools.borrow permission
  The Tool Library service lets a caller with the tools.borrow permission borrow a tool for themself,
  and lets only a caller with the tools.operate permission lend a tool to another member.

  @unit @REQ-1
  Scenario: A caller without the tools.borrow permission cannot loan a tool
    Given an inventory item is available
    And a caller who has no tools.borrow permission
    When the caller loans the item for their own member
    Then the loan is rejected with a forbidden error
    And no loan exists for the item

  @unit @REQ-5
  Scenario: members.manage does not allow lending to another member
    Given an inventory item is available
    And a caller who has the tools.borrow and members.manage permissions but not tools.operate
    When the caller loans the item for another member
    Then the loan is rejected with a forbidden error
    And no loan exists for the item
