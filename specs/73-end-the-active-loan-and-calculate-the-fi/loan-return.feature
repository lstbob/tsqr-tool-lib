Feature: Ending the loan on return and marking a loan as not returned
  A return ends the active loan with a fine from the loan's own policy values.
  A not-returned loan has its own status.

  @unit @REQ-1 @REQ-10
  Scenario: A return ends the active loan of the item
    Given a member has an active loan on an item that is due in 5 days
    When the item is returned
    Then the loan is no longer active
    And the loan has a returned date
    And the loan change is saved in the same transaction as the item return

  @unit @REQ-2
  Scenario: A late return records the fine from the loan's late fee per day
    Given a member has an active loan on an item with a late fee of 2.50 per day
    And the loan was due 3 days ago
    When the item is returned
    Then the loan status is Overdue
    And the fine on the loan is 7.50

  @unit @REQ-3
  Scenario: An on-time return records no fine
    Given a member has an active loan on an item that is due in 5 days
    When the item is returned
    Then the loan status is Returned
    And the fine on the loan is 0

  @unit @REQ-4
  Scenario: A member can loan the item again after returning it
    Given a member has returned an item they had on loan
    When the member loans the same item again
    Then the loan is accepted

  @unit @REQ-8
  Scenario: A return with no active loan still succeeds
    Given an inventory item is on loan but has no active loan record
    When the item is returned
    Then the return succeeds

  @unit @REQ-5 @REQ-7
  Scenario: Marking an active loan as not returned before the due date
    Given a member has an active loan that is due in 5 days
    When the loan is marked as not returned
    Then the loan status is NotReturned
    And the loan status is not Returned
    And the fine on the loan is 0

  @unit @REQ-5 @REQ-6
  Scenario: Marking an overdue loan as not returned records the fine
    Given a member has an active loan with a late fee of 1.50 per day
    And the loan was due 4 days ago
    When the loan is marked as not returned
    Then the loan status is NotReturned
    And the fine on the loan is 6.00

  @unit @REQ-9
  Scenario: A loan that is already returned cannot be marked as not returned
    Given a loan has status Returned
    When the loan is marked as not returned
    Then the request is rejected with a domain error
    And the loan status is Returned
