Feature: The Tool Library service scopes every read and write to the community of the caller
  The active community comes only from the signed community_id claim.
  A member of community B cannot see or change a row of community A.

  Background:
    Given community 1 has a member, a tool and an inventory item
    And community 2 has a member and no tool

  @unit @REQ-1
  Scenario Outline: A new aggregate gets the community of the caller
    Given the caller belongs to community 2
    When the caller runs the "<command>" command
    Then the new row has community 2

    Examples:
      | command         |
      | register member |
      | register tool   |
      | reserve tool    |
      | loan tool       |

  @unit @REQ-6 @REQ-7
  Scenario Outline: A command handler cannot change a row of community A for community B
    Given the caller belongs to community 2
    When the caller runs the "<command>" command on a row of community 1
    Then the result is a not-found error
    And the row of community 1 is unchanged

    Examples:
      | command            |
      | renew loan         |
      | return tool        |
      | mark tool as lost  |
      | suspend member     |
      | cancel reservation |

  @unit @REQ-8
  Scenario: A maintenance record keeps the community of its inventory item
    Given an inventory item of community 2 is marked for repair
    When the maintenance record is saved
    Then the maintenance record row has community 2
    And reading the record again returns community 2

  @unit @REQ-9
  Scenario: An update does not change the community of a row
    Given a stored loan of community 1
    When the loan is updated
    Then the update statement does not set the community
    And the update statement matches only rows of community 1

  @unit @REQ-10 @REQ-11
  Scenario: A loan is rejected when member and item belong to different communities
    Given a member of community 1
    And an inventory item of community 2
    When the member loans the item
    Then the loan is rejected with a domain error
    And no loan is saved

  @unit @REQ-12
  Scenario: A user is resolved only to a member of the caller's community
    Given a user is linked to a member of community 1
    When the caller belongs to community 2 and the service resolves the member of that user
    Then no member is found
