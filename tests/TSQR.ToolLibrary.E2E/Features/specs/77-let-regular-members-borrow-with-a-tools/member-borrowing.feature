@e2e
Feature: Regular members borrow tools with the tools.borrow permission
  The Tool Library service lets a caller with the tools.borrow permission borrow a tool for themself,
  and lets only a caller with the tools.operate permission lend a tool to another member.

  @api @REQ-2
  Scenario: A Regular member borrows a tool for themself
    Given I am signed in as the admin
    And member 104 is verified
    And a tool is registered with one inventory item
    And I am signed in as member 104
    When I loan the registered item to member 104
    Then the response status is 200

  @api @REQ-3
  Scenario: A Regular member cannot lend a tool to another member
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    And I am signed in as member 104
    When I loan the registered item to member 105
    Then the response status is 403

  @api @REQ-4
  Scenario: Staff with tools.operate lend a tool to another member
    Given I am signed in as the admin
    And member 104 is verified
    And a tool is registered with one inventory item
    When I loan the registered item to member 104
    Then the response status is 200
