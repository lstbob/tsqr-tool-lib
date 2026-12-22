@e2e
Feature: Loan read model and loan id on create
  Loans are read from the loan records of the caller's community, paged by the database,
  and creating a loan returns its id so the loan can be renewed or marked not returned.

  @api @REQ-1 @REQ-2
  Scenario: Loaning a tool returns the new loan id
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I loan the registered item to member 1
    Then the response status is 201
    And the response JSON has "loanId"
    And the response header "Location" points to the new loan

  @api @REQ-3
  Scenario: A rejected loan creates no loan
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    When I loan the registered item to member 2147483647
    Then the response status is 404
    And the loans of the registered tool list has 0 items

  @api @REQ-4 @REQ-11
  Scenario: The loan location returns the loan by its loan id
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    And I loaned the registered item to member 1
    When I read the loan at the returned location
    Then the response status is 200
    And the response JSON "loanId" is the returned loan id
    And the response JSON "itemId" is the registered "item"
    And the response JSON "toolId" is the registered "tool"
    And the response JSON "memberId" is "1"
    And the response JSON has "dueDate"
    And the response JSON "statusName" is "Active"

  @api @REQ-4 @REQ-7
  Scenario: The loans list for a tool shows the new loan with its loan id
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    And I loaned the registered item to member 1
    When I list the loans of the registered tool
    Then the response status is 200
    And the response JSON "items" has 1 items
    And the response JSON "items.0.loanId" is the returned loan id
    And the response JSON "items.0.id" is the returned loan id
    And the response JSON "items.0.itemId" is the registered "item"

  @api @REQ-5
  Scenario: The loans list is paged
    Given I am signed in as the admin
    When I send a GET request to "/api/loans?page=1&pageSize=1"
    Then the response status is 200
    And the response JSON "pageSize" is "1"
    And the response JSON "items" has at most 1 items

  @api @REQ-6 @REQ-7
  Scenario: Returned loans leave the default list and appear under the returned status
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    And I loaned the registered item to member 1
    And I returned the registered item
    When I list the loans of the registered tool
    Then the response JSON "items" has 0 items
    When I list the loans of the registered tool with status 2
    Then the response JSON "items" has 1 items
    And the response JSON "items.0.loanId" is the returned loan id

  @api @REQ-8
  Scenario: Another community cannot list or read the loan
    Given I am signed in as the admin
    And a tool is registered with one inventory item
    And I loaned the registered item to member 1
    And I am signed in as the staff of community 2
    When I list loans
    Then the response JSON "items" does not contain the returned loan id
    When I read the loan at the returned location
    Then the response status is 404

  @api @REQ-9 @REQ-12
  Scenario: A member without loans.manage cannot see another member's loan
    Given I am signed in as the admin
    And member 104 is verified
    And member 104 has an active loan
    And I am signed in as member 105 without the loans.manage permission
    When I list loans
    Then the response JSON "items" does not contain the loan of member 104
    When I read the loan of member 104
    Then the response status is 404

  @api @REQ-9 @REQ-11
  Scenario: The borrower sees their own loan
    Given I am signed in as the admin
    And member 104 is verified
    And member 104 has an active loan
    And I am signed in as member 104
    When I list loans
    Then the response JSON "items" contains the loan of member 104
    And every item in the response JSON "items" has "memberId" "104"
    When I read the loan of member 104
    Then the response status is 200

  @api @REQ-12
  Scenario: An unknown loan id is not found
    Given I am signed in as the admin
    When I send a GET request to "/api/loans/2147483647"
    Then the response status is 404

  @api @REQ-13
  Scenario: The borrower renews the loan by the returned id
    Given I am signed in as the admin
    And member 104 is verified
    And a tool is registered with one inventory item
    And I loaned the registered item to member 104
    And I am signed in as member 104
    When I renew the loan by the returned loan id
    Then the response status is 200
    And the loan due date is extended
