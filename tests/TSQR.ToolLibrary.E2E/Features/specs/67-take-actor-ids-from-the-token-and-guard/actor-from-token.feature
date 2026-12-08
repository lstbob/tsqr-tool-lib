@e2e
Feature: Actor identity comes from the token
  The Tool Library service takes the acting member from the signed-in caller's token subject, never from the request body,
  and only the holder of a loan, or staff with the loans.manage permission, can renew or return it.

  @api @REQ-1
  Scenario: Renew over HTTP by a non-borrower is forbidden
    Given member 101 has an active loan
    And I am signed in as member 102 without the loans.manage permission
    When I renew that loan
    Then the response status is 403
    And the loan due date is unchanged

  @api @REQ-4
  Scenario: Return over HTTP by a non-holder is forbidden
    Given member 101 holds an inventory item
    And I am signed in as member 102 without the loans.manage permission
    When I return that item
    Then the response status is 403
    And the item is still held by member 101

  @api @REQ-5
  Scenario: Return over HTTP by the holder succeeds
    Given member 101 holds an inventory item
    And I am signed in as member 101
    When I return that item
    Then the response status is 200
    And the item is available

  @api @REQ-7
  Scenario: Verify records the token member as the admin
    Given member 106 is not verified
    And I am signed in as member 103 with the members.manage permission
    When I verify member 106 and the body names admin 99
    Then the response status is 200
    And member 106 was verified by member 103

  @api @REQ-7
  Scenario: Approve access records the token member as the admin
    Given member 105 has a pending access request
    And I am signed in as member 103 with the members.manage permission
    When I approve access for member 105 and the body names admin 99
    Then the response status is 200
    And member 105 was verified by member 103

  @api @REQ-8
  Scenario: Register tool records the token member as the owner
    Given I am signed in as member 103 with the tools.manage permission
    When I register a tool and the body names owner 99
    Then the response status is 200
    And the new inventory item is owned by member 103

  @api @REQ-9
  Scenario: Request access needs a signed-in caller
    When I request member access without a token
    Then the response status is 401

  @api @REQ-10
  Scenario: Request access applies to the signed-in member
    Given I am signed in as member 104
    When I request member access and the body names member 106
    Then the response status is 200
    And member 104 has a pending access request
    And member 106 has no pending access request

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
