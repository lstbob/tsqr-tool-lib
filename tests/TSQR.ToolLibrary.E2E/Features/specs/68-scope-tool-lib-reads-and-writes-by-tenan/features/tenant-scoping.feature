@e2e
Feature: The Tool Library service scopes every read and write to the community of the caller
  The active community comes only from the signed community_id claim.
  A member of community B cannot see or change a row of community A.

  Background:
    Given community 1 has a member, a tool and an inventory item
    And community 2 has a member and no tool

  @api @REQ-2
  Scenario: A token without a community claim cannot read
    Given the caller has a valid token without the community_id claim
    When the caller requests the list of tools
    Then the response status is 403

  @api @REQ-2 @REQ-3
  Scenario: A token without a community claim cannot write
    Given the caller has a valid token without the community_id claim
    When the caller registers a member
    Then the response status is 403
    And no member row is written

  @api @REQ-4
  Scenario Outline: Community B sees none of the rows of community A in a list
    Given the caller belongs to community 2
    When the caller requests the list of "<resource>"
    Then the list holds no row of community 1
    And the total count does not count a row of community 1

    Examples:
      | resource            |
      | tools               |
      | members             |
      | inventory items     |
      | loans               |
      | reservations        |
      | maintenance records |
      | manufacturers       |

  @api @REQ-4
  Scenario: The dashboard counts only the community of the caller
    Given the caller belongs to community 2
    When the caller requests the dashboard statistics
    Then the figures count no tool, member, item or reservation of community 1

  @api @REQ-5
  Scenario Outline: Community B cannot read a row of community A by id
    Given the caller belongs to community 2
    When the caller requests the "<resource>" of community 1 by id
    Then the response status is 404

    Examples:
      | resource       |
      | tool           |
      | member         |
      | inventory item |
      | reservation    |

  @api @REQ-6 @REQ-7
  Scenario Outline: Community B cannot change a row of community A over HTTP
    Given the caller belongs to community 2
    When the caller sends the "<command>" request for a row of community 1
    Then the response status is 404
    And the row of community 1 is unchanged

    Examples:
      | command            |
      | renew loan         |
      | return tool        |
      | mark tool as lost  |
      | suspend member     |
      | cancel reservation |
