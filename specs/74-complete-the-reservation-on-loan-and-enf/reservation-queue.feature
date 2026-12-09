Feature: Reservation queue order and completion on loan
  A loan completes the holder's reservation. Only the next in line can pick up.
  Open queue positions of one item stay unique.

  @unit @REQ-1
  Scenario: Position 2 cannot confirm pickup before position 1
    Given an item has an open reservation at position 1 for member A
    And the item has a Pending reservation at position 2 for member B
    When member B confirms pickup of the reservation at position 2
    Then the confirmation is rejected with a domain error
    And the reservation at position 2 is still Pending

  @unit @REQ-2
  Scenario: The next in line can confirm pickup
    Given an item has a Pending reservation at position 1 for member A
    And the item has a Pending reservation at position 2 for member B
    When member A confirms pickup of the reservation at position 1
    Then the reservation at position 1 is Confirmed

  @unit @REQ-2 @REQ-7
  Scenario: A member can confirm pickup after the reservation ahead is cancelled
    Given an item has a Pending reservation at position 1 for member A
    And the item has a Pending reservation at position 2 for member B
    When the reservation of member A is cancelled
    Then the reservation of member B moves to position 1
    When member B confirms pickup of the reservation at position 1
    Then the reservation of member B is Confirmed

  @unit @REQ-3
  Scenario Outline: A loan completes the holder's open reservation
    Given member A has a <status> reservation at position 1 for an item
    When member A loans the item
    Then the loan is created
    And the reservation of member A is Completed
    And member A has no Active reservation for the item

    Examples:
      | status    |
      | Pending   |
      | Confirmed |
      | Active    |

  @unit @REQ-3
  Scenario: A loan leaves the reservations of other members unchanged
    Given member A has a Confirmed reservation at position 1 for an item
    And member B has a Pending reservation at position 2 for the item
    When member A loans the item
    Then the reservation of member B is still Pending

  @unit @REQ-4
  Scenario: A member who is not first in the queue cannot loan the item
    Given member A has a Pending reservation at position 1 for an item
    And member B has a Pending reservation at position 2 for the item
    When member B loans the item
    Then the loan is rejected with a domain error
    And no loan exists for member B
    And the reservation of member B is still Pending

  @unit @REQ-5
  Scenario: A Confirmed reservation of another member at the front blocks the loan
    Given member A has a Confirmed reservation at position 1 for an item
    When member C, who has no reservation, loans the item
    Then the loan is rejected with the error "Tool is reserved by another member."

  @unit @REQ-5
  Scenario: The reservation with the lowest position decides who is blocked
    Given member B has a Confirmed reservation at position 2 for an item
    And member A has a Confirmed reservation at position 1 for the item
    When member A loans the item
    Then the loan is created

  @unit @REQ-6
  Scenario: Completing a reservation moves the queue up
    Given an item has an Active reservation at position 1 for member A
    And the item has Pending reservations at positions 2 and 3 for members B and C
    When the reservation of member A is completed
    Then the reservation of member B is at position 1
    And the reservation of member C is at position 2

  @unit @REQ-7 @REQ-10
  Scenario: A cancellation does not change terminal reservations
    Given an item has a Completed reservation at position 3
    And the item has open reservations at positions 1, 2 and 4
    When the reservation at position 1 is cancelled
    Then the open reservations are at positions 1 and 3
    And the Completed reservation is still at position 3
    And the Completed reservation is not saved

  @unit @REQ-8
  Scenario: A new reservation takes the position after the highest open position
    Given an item has open reservations at positions 1 and 3
    And the item has a Completed reservation at position 5
    When a member reserves the item
    Then the new reservation is at position 4

  @unit @REQ-8
  Scenario: The first reservation of an item takes position 1
    Given an item has no open reservation
    When a member reserves the item
    Then the new reservation is at position 1

  @unit @REQ-9
  Scenario: A return does not notify the holder whose reservation completed on loan
    Given member A loaned the item with a Confirmed reservation at position 1
    And member B has a Pending reservation at position 1 after the shift
    When the item is returned
    Then member B is notified as next in line
    And member A is not notified
