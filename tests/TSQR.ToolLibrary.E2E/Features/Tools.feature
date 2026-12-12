@e2e
Feature: Tool catalog
  A signed-in caller browses the tools of their community through the gateway.

  Background:
    Given I am signed in as the admin

  @api @REQ-1
  Scenario: The tool list returns the first page of 20 tools by default
    When I send a GET request to "/api/tools"
    Then the response status is 200
    And the response JSON "page" is "1"
    And the response JSON "pageSize" is "20"
    And the response JSON "totalCount" is at least 20
    And the response JSON "items" has 20 items

  @api @REQ-2
  Scenario: The tool list returns page 2 with a page size of 5
    When I send a GET request to "/api/tools?page=2&pageSize=5"
    Then the response status is 200
    And the response JSON "page" is "2"
    And the response JSON "pageSize" is "5"
    And the response JSON "items" has 5 items

  @api @REQ-3
  Scenario Outline: The tool list rejects paging values outside the range
    When I send a GET request to "/api/tools?<query>"
    Then the response status is 400

    Examples:
      | query         |
      | page=0        |
      | pageSize=0    |
      | pageSize=101  |

  @api @REQ-4
  Scenario: The manufacturers list includes DeWalt
    When I send a GET request to "/api/manufacturers"
    Then the response status is 200
    And the response JSON "$" has an item where "name" is "DeWalt"

  @api @REQ-5
  Scenario: A caller reads one tool by its id
    Given a tool is registered with one inventory item
    When I read the registered tool
    Then the response status is 200
    And the response JSON "id" is the registered "tool id"
    And the response JSON "model" is the registered "model"
    And the response JSON "manufacturerName" is "DeWalt"
    And the response JSON "toolTypeName" is "Power Tool"

  @api @REQ-6
  Scenario: A caller reads a tool that does not exist
    When I send a GET request to "/api/tools/2147483647"
    Then the response status is 404

  @api @REQ-7
  Scenario: A caller reads the tool statistics
    When I send a GET request to "/api/tools/stats"
    Then the response status is 200
    And the response JSON "byType" has an item where "label" is "Hand Tool"
    And the response JSON "byScarcity" has an item where "label" is "Critical"
