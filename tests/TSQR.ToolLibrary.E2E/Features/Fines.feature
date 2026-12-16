@e2e
Feature: Fine payments and waivers
  Staff with loans.manage record payments and waivers on a member's fine account.
  A member can read their own fine balance.

  @api @REQ-13
  Scenario: Staff read the fine balance of a member
    Given I am signed in as the admin
    When I send a GET request to "/api/members/1/fines"
    Then the response status is 200
    And the response JSON "memberId" is "1"
    And the response JSON "currency" is "EUR"

  @api @REQ-13
  Scenario: A member reads their own fine balance
    Given I am signed in as member 102 without the loans.manage permission
    When I send a GET request to "/api/members/102/fines"
    Then the response status is 200
    And the response JSON "currency" is "EUR"

  @api @REQ-14
  Scenario: A member cannot read the fines of another member
    Given I am signed in as member 102 without the loans.manage permission
    When I send a GET request to "/api/members/101/fines"
    Then the response status is 403

  @api @REQ-10
  Scenario: A member without loans.manage cannot record a payment
    Given I am signed in as member 102 without the loans.manage permission
    When I send a POST request to "/api/members/102/fines/pay" with body:
      """
      { "amount": 1.00 }
      """
    Then the response status is 403

  @api @REQ-10
  Scenario: A member without loans.manage cannot record a waiver
    Given I am signed in as member 102 without the loans.manage permission
    When I send a POST request to "/api/members/102/fines/waive" with body:
      """
      { "amount": 1.00, "reason": "Goodwill" }
      """
    Then the response status is 403

  @api @REQ-8
  Scenario: A payment above the balance is rejected
    Given I am signed in as the admin
    When I send a POST request to "/api/members/1/fines/pay" with body:
      """
      { "amount": 100000.00 }
      """
    Then the response status is 400

  @api @REQ-8
  Scenario: A payment of zero is rejected
    Given I am signed in as the admin
    When I send a POST request to "/api/members/1/fines/pay" with body:
      """
      { "amount": 0 }
      """
    Then the response status is 400

  @api @REQ-9
  Scenario: A waiver without a reason is rejected
    Given I am signed in as the admin
    When I send a POST request to "/api/members/1/fines/waive" with body:
      """
      { "amount": 1.00, "reason": "" }
      """
    Then the response status is 400

  @api @REQ-15
  Scenario: The fines of an unknown member are not found
    Given I am signed in as the admin
    When I send a GET request to "/api/members/999999/fines"
    Then the response status is 404

  @api @REQ-15
  Scenario: A payment for an unknown member is not found
    Given I am signed in as the admin
    When I send a POST request to "/api/members/999999/fines/pay" with body:
      """
      { "amount": 1.00 }
      """
    Then the response status is 404
