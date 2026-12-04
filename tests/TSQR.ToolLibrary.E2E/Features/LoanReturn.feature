@e2e
Feature: Loan ends on return
  Returning a tool ends the member's loan, so the member can borrow the same tool again.

  @api @REQ-1 @REQ-3 @REQ-4 @REQ-10
  Scenario: A member loans a tool, returns it, and loans it again
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I loan the registered item to member 1
    Then the response status is 200
    When I return the registered item
    Then the response status is 200
    When I loan the registered item to member 1
    Then the response status is 200
    When I read the inventory item of the registered tool
    Then the response status is 200
    And the response JSON "status" is "3"
    And the response JSON "currentHolderId" is "1"
