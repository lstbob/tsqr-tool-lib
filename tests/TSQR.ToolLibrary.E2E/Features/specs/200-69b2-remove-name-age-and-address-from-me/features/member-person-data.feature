@e2e
Feature: Keep copied person data out of the member
  A member has no name, age or address of its own. Staff type the name when they register
  a member, and the Tool Library shows it from the name copy.

  @api @REQ-2 @REQ-6
  Scenario: Staff register a member and read it back with only the full name
    Given I am signed in as the admin
    When I register a member named "Ada" "" "Lovelace" without age and address
    Then the response status is 200
    When I read the registered member
    Then the response status is 200
    And the response JSON "fullName" is "Ada Lovelace"
    And the response JSON does not have "firstName"
    And the response JSON does not have "middleName"
    And the response JSON does not have "lastName"
    And the response JSON does not have "age"
    And the response JSON does not have "address"

  @api @REQ-2 @REQ-6
  Scenario: The member list shows the typed name and no copied person data
    Given I am signed in as the admin
    And I registered a member named "Grace" "Brewster" "Hopper"
    When I send a GET request to "/api/members?search=brewster hopper"
    Then the response status is 200
    And the response JSON "items" has an item where "fullName" is "Grace Brewster Hopper"
    And the response JSON "items" has no item with "firstName"
    And the response JSON "items" has no item with "age"

  @api @REQ-5
  Scenario: The API rejects a registration without a last name
    Given I am signed in as the admin
    When I register a member named "Ada" "" "" without age and address
    Then the response status is 400

  @api @REQ-10
  Scenario: The API rejects an invalid email address
    Given I am signed in as the admin
    When I register a member with the email "not-an-email" and the phone number "555-0100"
    Then the response status is 400

  @api @REQ-11
  Scenario: The API rejects an invalid phone number
    Given I am signed in as the admin
    When I register a member with the email "ada@example.test" and the phone number "call me"
    Then the response status is 400
