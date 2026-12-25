Feature: Remove the dead Tool Library model and take the late fee only from Policy
  The Tool Library domain no longer carries copies of the Communities geography,
  unused services or speculative NoSQL contracts, and the late fee comes only
  from the lending policy.

  @unit @REQ-1
  Scenario: The copied geography entities are gone
    Given the Tool Library domain model
    When I look for the Location, Country, CountryId and Address types
    Then none of them exist

  @unit @REQ-2
  Scenario: Tool scarcity is still recorded per location
    Given a registered tool
    And a location identified by 3
    When a coordinator sets the tool's scarcity at location 3 to High
    Then the tool reports High scarcity at location 3

  @unit @REQ-3
  Scenario: The unused member verification service is gone
    Given the Tool Library domain model
    When I look for the member verification service
    Then it does not exist

  @unit @REQ-4
  Scenario: The unimplemented document store contracts are gone
    Given the Tool Library domain model
    When I look for the NoSQL and document repository contracts
    Then neither exists

  @unit @REQ-5
  Scenario: Fine calculation offers no built-in fee
    Given the fine calculation service
    When I list the ways to calculate a fine
    Then the only way takes the late fee per day from the caller

  @unit @REQ-5
  Scenario: Fine calculation uses the fee it is given
    Given a loan that was due 3 days before it was returned
    When the fine is calculated with a late fee of 2.50 per day
    Then the fine is 7.50

  @unit @REQ-5
  Scenario: No fine is due for an on-time return
    Given a loan that is returned before its due date
    When the fine is calculated with a late fee of 2.50 per day
    Then the fine is 0

  @unit @REQ-6
  Scenario: A loan cannot be created without a late fee
    Given the loan aggregate
    When I list the ways to create a loan
    Then every way requires the late fee per day to be passed in
    And the loan defines no default late fee

  @unit @REQ-7
  Scenario: An overdue loan accrues the fee its policy set at checkout
    Given a lending policy with a late fee of 0.75 per day
    And a loan created with that policy's late fee
    When the loan is ended 4 days after its due date
    Then the loan has accrued a fine of 3.00

  @unit @REQ-8
  Scenario: A negative late fee is rejected
    Given a loan that was due 3 days before it was returned
    When the fine is calculated with a late fee of -1.00 per day
    Then the calculation fails with a validation error
