Feature: Loan read scoping and loan creation response in the controllers
  The loans controllers scope reads to the caller and return the created loan id.

  @unit @REQ-1 @REQ-2
  Scenario: The loan endpoint answers Created with the loan id and location
    Given the loan command creates loan 42
    And the caller is member 7 with the tools.borrow permission
    When member 7 loans an item for themself
    Then the result is Created with location "/api/loans/42"
    And the result body has loan id 42

  @unit @REQ-1
  Scenario: The loan endpoint declares a Created response
    When the loan endpoint's declared responses are inspected
    Then they include 201 Created

  @unit @REQ-1
  Scenario: The loan command returns the id assigned to the stored loan
    Given an eligible member, an available item and a lending policy
    And the loan store assigns id 42 to the new loan
    When the member loans the item
    Then the command succeeds with loan id 42

  @unit @REQ-3
  Scenario: A loan for another member without tools.operate is forbidden
    Given the caller is member 7 with the tools.borrow permission
    When member 7 loans an item for member 8
    Then the result is Forbidden
    And no loan is created

  @unit @REQ-9
  Scenario: Staff with loans.manage read all loans of the community
    Given the caller is member 3 with the loans.manage permission
    When the caller lists loans
    Then the loans query may read all loans of the community

  @unit @REQ-9
  Scenario: A member without loans.manage reads only their own loans
    Given the caller is member 7 without the loans.manage permission
    When the caller lists loans
    Then the loans query is limited to member 7

  @unit @REQ-10
  Scenario: An unlinked caller without loans.manage reads no loans
    Given the caller is not linked to a member and lacks the loans.manage permission
    When the caller lists loans
    Then the loans query is limited to no member

  @unit @REQ-5 @REQ-7
  Scenario: List filters and paging reach the loans query unchanged
    Given the caller is member 3 with the loans.manage permission
    When the caller lists loans of member 9, tool 5, status 2, page 3 with page size 10
    Then the loans query has member 9, tool 5, status 2, page 3 and page size 10

  @unit @REQ-12
  Scenario: Reading a loan that the query cannot see is not found
    Given the loan query finds no loan 99 for the caller
    When the caller reads loan 99
    Then the result is Not Found

  @unit @REQ-11
  Scenario: Reading a visible loan returns it with the caller's scope
    Given the caller is member 7 without the loans.manage permission
    And the loan query finds loan 42 of member 7
    When the caller reads loan 42
    Then the result is loan 42
    And the loan query was limited to member 7
