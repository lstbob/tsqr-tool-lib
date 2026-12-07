@e2e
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

  @api @REQ-1
  Scenario: Renew over HTTP by a non-borrower is forbidden
    Given member 7 has an active loan
    And I am signed in as member 8 without the loans.manage permission
    When I renew that loan
    Then the response status is 403
    And the loan due date is unchanged

  @api @REQ-4
  Scenario: Return over HTTP by a non-holder is forbidden
    Given member 7 holds an inventory item
    And I am signed in as member 8 without the loans.manage permission
    When I return that item
    Then the response status is 403
    And the item is still held by member 7

  @api @REQ-5
  Scenario: Return over HTTP by the holder succeeds
    Given member 7 holds an inventory item
    And I am signed in as member 7
    When I return that item
    Then the response status is 200
    And the item is available

  @api @REQ-7
  Scenario: Verify records the token member as the admin
    Given member 5 is not verified
    And I am signed in as member 9 with the members.manage permission
    When I verify member 5 and the body names admin 99
    Then the response status is 200
    And member 5 was verified by member 9

  @api @REQ-7
  Scenario: Approve access records the token member as the admin
    Given member 5 has a pending access request
    And I am signed in as member 9 with the members.manage permission
    When I approve access for member 5 and the body names admin 99
    Then the response status is 200
    And member 5 was verified by member 9

  @api @REQ-8
  Scenario: Register tool records the token member as the owner
    Given I am signed in as member 9 with the tools.manage permission
    When I register a tool and the body names owner 99
    Then the response status is 200
    And the new inventory item is owned by member 9

  @api @REQ-9
  Scenario: Request access needs a signed-in caller
    When I request member access without a token
    Then the response status is 401

  @api @REQ-10
  Scenario: Request access applies to the signed-in member
    Given I am signed in as member 5
    When I request member access and the body names member 6
    Then the response status is 200
    And member 5 has a pending access request
    And member 6 has no pending access request

  @api @REQ-11
  Scenario Outline: A token subject that is not linked to a member is forbidden
    Given I am signed in with a token subject that is not linked to any member and has the permissions the endpoint needs
    When I call "<endpoint>"
    Then the response status is 403
    And no data is changed

    Examples:
      | endpoint                  |
      | POST /api/members/request-access |
      | POST /api/members/approve-access |
      | POST /api/members/verify         |
      | POST /api/tools/register         |
