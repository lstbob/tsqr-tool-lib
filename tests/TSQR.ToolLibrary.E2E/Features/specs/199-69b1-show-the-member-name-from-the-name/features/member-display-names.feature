@e2e
Feature: Show the member name from the name copy
  Staff see one name for each member in every list. The name comes from identity
  when the member has a linked account with a name, otherwise from the name staff typed.

  @api @REQ-16 @REQ-17
  Scenario: Staff register a member without age and address
    Given I am signed in as the admin
    When I register a member named "Ada" "" "Lovelace" without age and address
    Then the response status is 200
    When I read the registered member
    Then the response status is 200
    And the response JSON "age" is "0"
    And the response JSON "address" is ""
    And the response JSON has "firstName"
    And the response JSON has "lastName"

  @api @REQ-8 @REQ-9 @REQ-11 @REQ-14
  Scenario: The member list shows the typed name in the format First Middle Last
    Given I am signed in as the admin
    And I registered a member named "Grace" "Brewster" "Hopper"
    When I send a GET request to "/api/members?search=brewster hopper"
    Then the response status is 200
    And the response JSON "items" has an item where "fullName" is "Grace Brewster Hopper"

  @api @REQ-9 @REQ-11
  Scenario: The member detail shows the typed name
    Given I am signed in as the admin
    And I registered a member named "Alan" "" "Turing"
    When I read the registered member
    Then the response JSON "fullName" is "Alan Turing"
