@e2e
Feature: Tool reservations
  A signed-in member reserves a tool through the gateway.

  @api @REQ-8
  Scenario: A member reserves an inventory item and reads the reservation
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I reserve the registered item for member 1
    Then the response status is 200
    When I read the reservation I created
    Then the response status is 200
    And the response JSON "itemId" is the registered "item id"
    And the response JSON "memberId" is "1"
    And the response JSON "status" is "1"
    And the response JSON "queuePosition" is "1"

  @api @REQ-9
  Scenario: A caller who is not signed in cannot reserve
    Given I am not signed in
    When I send a POST request to "/api/reservations/create" with body:
      """
      { "itemId": 1, "memberId": 1, "reservationDate": "2030-01-01T00:00:00Z" }
      """
    Then the response status is 401

  @api @REQ-10
  Scenario: A signed-in caller cannot reserve an inventory item that does not exist
    Given I am signed in as the admin
    When I send a POST request to "/api/reservations/create" with body:
      """
      { "itemId": 2147483647, "memberId": 1, "reservationDate": "2030-01-01T00:00:00Z" }
      """
    Then the response status is 404
