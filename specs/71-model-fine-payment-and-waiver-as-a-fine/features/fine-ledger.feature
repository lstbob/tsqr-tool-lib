Feature: Fine ledger for each member
  Fines are a ledger of Accrued, Paid and Waived entries on a fine account.
  Borrowing eligibility reads the balance of the ledger, so a member who pays can borrow again.

  @unit @REQ-1
  Scenario: A fine amount is money in a currency
    Given an amount of 7.50 in EUR
    When the amount is created as money
    Then the money is 7.50 EUR

  @unit @REQ-1
  Scenario Outline: Invalid money is rejected
    Given an amount of <amount> in <currency>
    When the amount is created as money
    Then a validation error for "<field>" is returned

    Examples:
      | amount | currency | field    |
      | -1.00  | EUR      | amount   |
      | 1.005  | EUR      | amount   |
      | 1.00   | eur      | currency |
      | 1.00   | EURO     | currency |

  @unit @REQ-1
  Scenario: Money in different currencies cannot be added
    Given money of 5.00 EUR and money of 5.00 USD
    When the two amounts are added
    Then a domain error for "currency" is returned

  @unit @REQ-2 @REQ-5
  Scenario: A late return accrues the fine on the fine account
    Given member 7 has a fine account with a balance of 0.00 EUR
    And member 7 has an active loan that was due 3 days ago with a late fee of 2.50 per day
    When the tool of that loan is returned
    Then the fine account of member 7 has one Accrued entry of 7.50 EUR for that loan
    And the balance of member 7 is 7.50 EUR

  @unit @REQ-2
  Scenario: A loan marked as not returned after the due date accrues the fine
    Given member 7 has an active loan that was due 2 days ago with a late fee of 1.00 per day
    When the loan is marked as not returned
    Then the loan raises one overdue event with a fine of 2.00 for member 7

  @unit @REQ-2
  Scenario: A tool lost after the due date accrues the fine
    Given member 7 has an active loan that was due 2 days ago with a late fee of 1.00 per day
    When the item of the loan is marked as lost
    Then the loan raises one overdue event with a fine of 2.00 for member 7

  @unit @REQ-2
  Scenario: A return before the due date accrues no fine
    Given member 7 has an active loan that is due in 3 days
    When the tool of that loan is returned
    Then no Accrued entry is recorded for member 7

  @unit @REQ-3
  Scenario: The first fine opens a fine account in EUR
    Given member 7 has no fine account
    When a fine of 4.00 accrues for a loan of member 7
    Then a fine account in EUR is created for member 7
    And the balance of member 7 is 4.00 EUR

  @unit @REQ-4
  Scenario: A loan cannot accrue a fine twice
    Given member 7 has a fine account with an Accrued entry of 4.00 EUR for loan 11
    When a fine of 4.00 EUR accrues again for loan 11
    Then a domain error for "loanId" is returned
    And the balance of member 7 is 4.00 EUR

  @unit @REQ-5 @REQ-6 @REQ-7
  Scenario: The balance is accrued minus paid minus waived
    Given member 7 has a fine account with Accrued entries of 30.00 EUR and 20.00 EUR
    When a payment of 15.00 EUR is recorded
    And a waiver of 5.00 EUR is recorded with the reason "Tool was faulty"
    Then the balance of member 7 is 30.00 EUR
    And the fine account has one Paid entry of 15.00 EUR
    And the fine account has one Waived entry of 5.00 EUR with the reason "Tool was faulty"

  @unit @REQ-8
  Scenario Outline: An invalid payment leaves the balance unchanged
    Given member 7 has a fine account with a balance of 10.00 EUR
    When a payment of <amount> EUR is recorded
    Then the payment is rejected
    And the balance of member 7 is 10.00 EUR

    Examples:
      | amount |
      | 0.00   |
      | 10.01  |

  @unit @REQ-8
  Scenario: A waiver above the balance is rejected
    Given member 7 has a fine account with a balance of 10.00 EUR
    When a waiver of 12.00 EUR is recorded with the reason "Goodwill"
    Then a domain error for "amount" is returned
    And the balance of member 7 is 10.00 EUR

  @unit @REQ-9
  Scenario Outline: A waiver needs a short reason
    Given member 7 has a fine account with a balance of 10.00 EUR
    When a waiver of 5.00 EUR is recorded with a reason of <length> characters
    Then a validation error for "reason" is returned

    Examples:
      | length |
      | 0      |
      | 501    |

  @unit @REQ-11
  Scenario: A member above the fine limit cannot borrow
    Given member 7 is verified and active
    And member 7 has a fine account with a balance of 60.00 EUR
    When member 7 asks to borrow an available tool
    Then the loan is rejected with the error code "outstandingFineBalance"

  @unit @REQ-12
  Scenario: A member who pays the balance can borrow again
    Given member 7 is verified and active
    And member 7 has a fine account with a balance of 60.00 EUR
    And a payment of 60.00 EUR is recorded for member 7
    When member 7 asks to borrow an available tool
    Then the loan is created

  @unit @REQ-12
  Scenario: A member who gets a waiver down to the limit can borrow again
    Given member 7 is verified and active
    And member 7 has a fine account with a balance of 60.00 EUR
    And a waiver of 10.00 EUR is recorded for member 7 with the reason "First late return"
    When member 7 asks to borrow an available tool
    Then the loan is created

  @unit @REQ-12
  Scenario: A member without a fine account can borrow
    Given member 7 is verified and active
    And member 7 has no fine account
    When member 7 asks to borrow an available tool
    Then the loan is created

  @unit @REQ-15
  Scenario: A payment for a member outside the community is not found
    Given member 99 does not exist in the active community
    When a payment of 5.00 EUR is recorded for member 99
    Then a not found error is returned

  @unit @REQ-16
  Scenario: Fine account queries send the community of the caller
    Given the caller belongs to community 2
    When the fine account of member 1 is loaded
    Then every SQL statement filters by community 2

  @unit @REQ-17
  Scenario: The fine account update checks the row version
    Given the fine account mapping
    When the update and delete statements of the mapping are read
    Then the update statement filters by the row version and the community
    And the delete statement filters by the row version and the community

  @unit @REQ-18
  Scenario: The local init script has the fine ledger tables
    Given the local docker init script and the deploy script 34-tool-library-fine-accounts.sql
    When the fine ledger tables of the two scripts are compared
    Then both scripts create FineAccounts and FineLedgerEntries with the same columns, constraints and indexes
