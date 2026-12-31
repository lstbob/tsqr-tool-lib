Feature: Show the member name from the name copy
  Staff see one name for each member in every list. The name comes from identity
  when the member has a linked account with a name, otherwise from the name staff typed.

  @unit @REQ-1 @REQ-3
  Scenario: A registered user gets a name copy
    Given the user "u-1" has no name copy
    When identity reports that user "u-1" registered with the name "Ada Lovelace" and an email
    Then the name copy of user "u-1" is "Ada Lovelace" with version 0
    And no email of user "u-1" is stored

  @unit @REQ-2
  Scenario: A late registration does not overwrite a newer name
    Given the name copy of user "u-1" is "Ada King" with version 3
    When identity reports that user "u-1" registered with the name "Ada Lovelace"
    Then the name copy of user "u-1" is "Ada King" with version 3

  @unit @REQ-4
  Scenario: A name change for an unknown user adds the name copy
    Given the user "u-2" has no name copy
    When identity reports that user "u-2" changed the name to "Grace Hopper" with version 2
    Then the name copy of user "u-2" is "Grace Hopper" with version 2

  @unit @REQ-5 @REQ-13
  Scenario: A newer name change updates the name in the lists
    Given member "Ada" is linked to user "u-1"
    And the name copy of user "u-1" is "Ada Lovelace" with version 1
    When identity reports that user "u-1" changed the name to "Ada King" with version 2
    Then the member list shows "Ada King" for member "Ada"

  @unit @REQ-6
  Scenario Outline: An older or equal name change changes nothing
    Given the name copy of user "u-1" is "Ada King" with version 2
    When identity reports that user "u-1" changed the name to "Ada Byron" with version <version>
    Then the name copy of user "u-1" is "Ada King" with version 2

    Examples:
      | version |
      | 1       |
      | 2       |

  @unit @REQ-7
  Scenario: A repeated event changes nothing
    Given identity reported that user "u-1" changed the name to "Ada King" with version 2 as event "e-1"
    And the name copy of user "u-1" was then set to "Ada Byron" with version 3
    When event "e-1" is delivered again
    Then the name copy of user "u-1" is "Ada Byron" with version 3

  @unit @REQ-8
  Scenario: Registration writes the typed name in the same transaction
    When staff register a member named "Grace" "Brewster" "Hopper"
    Then the typed name "Grace Brewster Hopper" is saved for the new member before the commit
    And the Members row keeps the first, middle and last name

  @unit @REQ-8
  Scenario: A failed registration writes no typed name
    When staff register a member without a last name
    Then the registration fails with a validation error
    And no typed name is saved

  @unit @REQ-9 @REQ-10
  Scenario: A member with a linked account shows the account name in every list
    Given member "Ada" with the typed name "Ada Lovelace" is linked to user "u-1"
    And the name copy of user "u-1" is "Ada King" with version 1
    And member "Ada" has a reservation, a loan, holds an inventory item and reported a repair
    When staff read the member, reservation, inventory, loan and maintenance lists
    Then each list shows "Ada King" for member "Ada"

  @unit @REQ-12
  Scenario: A member registered before this change shows the Members name
    Given a member row "Alan" "Mathison" "Turing" without a typed name and without an account
    When staff read the member list
    Then the member list shows "Alan Mathison Turing" for that member

  @unit @REQ-14 @REQ-15
  Scenario: Search and sort use the display name
    Given members with the display names "Zoe Adams", "Ada King" and "Bob Young"
    When staff search the member list for "king"
    Then the member list holds only "Ada King"
    When staff read the member list without a search
    Then the members are ordered "Ada King", "Bob Young", "Zoe Adams"

  @unit @REQ-16
  Scenario: The register request accepts a missing age and address
    Given a register member request without age and address
    When the request is validated
    Then the request is valid
    And the member is created with age 0 and an empty address

  @unit @REQ-18
  Scenario: The consumer is registered when a broker is configured
    Given the service configuration sets RabbitMq:Host
    When the service container is built
    Then handlers for UserRegistered and UserNameChanged are registered
    And the inbox store and the inbox unit of work are registered
    And the consumer service name is "tsqr-tool-lib"

  @unit @REQ-19
  Scenario: The service starts without a broker
    Given the service configuration has no RabbitMq:Host
    When the service container is built
    Then no integration event consumer is registered

  @unit @REQ-20
  Scenario: The docker init script defines the name tables and view
    When the docker init script is read
    Then it defines MemberAccounts, UserNames, MemberNames and processed_integration_events with IF NOT EXISTS
    And it defines the view MemberDisplayNames with CREATE OR REPLACE
