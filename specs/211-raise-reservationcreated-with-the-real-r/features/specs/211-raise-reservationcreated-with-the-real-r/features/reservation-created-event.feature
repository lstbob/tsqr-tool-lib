Feature: ReservationCreated carries the real reservation id
  The reservation-created domain event must identify the saved reservation, not the id 0 that exists before the insert.

  @unit @REQ-1
  Scenario: Creating a reservation raises no event
    Given an inventory item, a member and a policy that allows 14 days of reservation
    When a new reservation is created with the policy
    Then the reservation has no pending domain events

  @unit @REQ-2
  Scenario: A saved reservation raises the event with its assigned id
    Given a new reservation that the database has assigned id 42
    When the reservation is marked as created
    Then the reservation has exactly one ReservationCreated event
    And the event carries reservation id 42
    And the event carries the item, member, reservation date and queue position of the reservation

  @unit @REQ-3
  Scenario: An unsaved reservation cannot be marked as created
    Given a new reservation that has no assigned id
    When the reservation is marked as created
    Then the result is a domain error
    And the reservation has no pending domain events

  @unit @REQ-4
  Scenario: The reserve command dispatches the event with the saved id
    Given a member who may reserve and an inventory item with a lending policy
    And the repository assigns id 7 to the new reservation on insert
    When the member reserves the item
    Then the command returns reservation id 7
    And the dispatched ReservationCreated event carries reservation id 7
    And the event is dispatched before the transaction is committed

  @unit @REQ-5
  Scenario: The first reservation still holds an available item
    Given an available inventory item with an empty reservation queue
    When the ReservationCreated event for queue position 1 with a real reservation id is handled
    Then the inventory item is reserved
