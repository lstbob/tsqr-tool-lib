@e2e
Feature: Reservation queue through the gateway
  Members reserve the same tool and pick it up in queue order.

  @api @REQ-1
  Scenario: Position 2 cannot confirm pickup before position 1
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I reserve the registered item for member 1
    Then the response status is 200
    When I reserve the registered item for member 2
    Then the response status is 200
    When I confirm pickup of the reservation of member 2
    Then the response status is 400
    When I read the reservation of member 2
    Then the response JSON "status" is "1"

  @api @REQ-2
  Scenario: The next in line confirms pickup
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I reserve the registered item for member 1
    Then the response status is 200
    When I reserve the registered item for member 2
    Then the response status is 200
    When I confirm pickup of the reservation of member 1
    Then the response status is 200
    When I read the reservation of member 1
    Then the response JSON "status" is "2"

  @api @REQ-3
  Scenario: A loan completes the reservation of the borrower
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I reserve the registered item for member 1
    Then the response status is 200
    When I loan the registered item to member 1
    Then the response status is 200
    When I read the reservation of member 1
    Then the response JSON "status" is "5"

  @api @REQ-4
  Scenario: A member who is not first in the queue cannot loan the item
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I reserve the registered item for member 1
    Then the response status is 200
    When I reserve the registered item for member 2
    Then the response status is 200
    When I loan the registered item to member 2
    Then the response status is 400

  @api @REQ-5
  Scenario: A Confirmed reservation of another member blocks the loan
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I reserve the registered item for member 1
    Then the response status is 200
    When I confirm pickup of the reservation of member 1
    Then the response status is 200
    When I loan the registered item to member 3
    Then the response status is 400

  @api @REQ-6 @REQ-8
  Scenario: The queue moves up after the borrower loans the item
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I reserve the registered item for member 1
    Then the response status is 200
    When I reserve the registered item for member 2
    Then the response status is 200
    When I read the reservation of member 2
    Then the response JSON "queuePosition" is "2"
    When I loan the registered item to member 1
    Then the response status is 200
    When I read the reservation of member 2
    Then the response JSON "queuePosition" is "1"

  @api @REQ-7
  Scenario: A cancellation moves the queue up
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I reserve the registered item for member 1
    Then the response status is 200
    When I reserve the registered item for member 2
    Then the response status is 200
    When I cancel the reservation of member 1
    Then the response status is 200
    When I read the reservation of member 2
    Then the response JSON "queuePosition" is "1"

  @api @REQ-9
  Scenario: A return after the loan leaves the borrower's reservation completed
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I reserve the registered item for member 1
    Then the response status is 200
    When I reserve the registered item for member 2
    Then the response status is 200
    When I loan the registered item to member 1
    Then the response status is 200
    When I return the registered item
    Then the response status is 200
    When I read the reservation of member 1
    Then the response JSON "status" is "5"
