@e2e
Feature: Tool loans
  A signed-in member borrows an available tool through the gateway.

  @api @REQ-11
  Scenario: A member loans an available inventory item
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I loan the registered item to member 1
    Then the response status is 200
    When I read the inventory item of the registered tool
    Then the response status is 200
    And the response JSON "status" is "3"
    And the response JSON "currentHolderId" is "1"

  @api @REQ-12
  Scenario: A loan for a member that does not exist is rejected
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I loan the registered item to member 2147483647
    Then the response status is 404
