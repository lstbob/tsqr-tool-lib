@e2e
Feature: Keep copied person data out of the member
  A member has no name, age or address of its own. Staff type the name when they register
  a member, and the Tool Library shows it from the name copy.

  @unit @REQ-1
  Scenario: The member aggregate has no name, age or address
    Given the Member aggregate type
    When its public properties are listed
    Then it has no property FirstName, MiddleName, LastName, Age, Address or TypedFullName
    And its Email property is an EmailAddress value object
    And its PhoneNumber property is a PhoneNumber value object

  @unit @REQ-3
  Scenario: The register request has no age and no address
    Given the register member request type
    When its properties are listed
    Then it has no property Age or Address
    And a request with first name, last name, email, phone number and status is valid

  @unit @REQ-2
  Scenario: The member read models have only the full name
    Given the member list item and the member detail types
    When their properties are listed
    Then both have FullName
    And neither has FirstName, MiddleName, LastName, Age or Address

  @unit @REQ-4
  Scenario: Registration writes the joined typed name before the commit
    Given staff register a member with first name " Ada ", middle name "" and last name "Lovelace"
    When the register member command runs
    Then "Ada Lovelace" is written to MemberNames for the new member id
    And the name is written after the member is added and before the commit

  @unit @REQ-5
  Scenario Outline: Registration without a first or last name fails
    Given staff register a member with first name "<first>" and last name "<last>"
    When the register member command runs
    Then the result is a ValidationError
    And no Members row and no MemberNames row is written

    Examples:
      | first | last     |
      |       | Lovelace |
      | Ada   |          |

  @unit @REQ-7
  Scenario: The identity name wins over the typed name
    Given a member with the typed name "Ada Lovelace"
    And the member is linked to an account
    And identity sent the name "Ada King" for that account
    When the member name is read
    Then the member name is "Ada King"

  @unit @REQ-8
  Scenario: The member insert omits the old columns
    Given the member mapping
    When the insert SQL and the insert parameters are read
    Then they contain none of FirstName, MiddleName, LastName, Age and Address

  @unit @REQ-9
  Scenario: An update of an old member keeps its old columns
    Given a member row with first name "Old", last name "Name", age 30 and address "1 Test Street"
    When the member is loaded, suspended and saved
    Then the update SQL and the update parameters contain none of FirstName, MiddleName, LastName, Age and Address
    And the row still has first name "Old", last name "Name", age 30 and address "1 Test Street"

  @unit @REQ-10
  Scenario Outline: An invalid email address is a ValidationError
    When a member is created with the email "<email>"
    Then the result is a ValidationError on "email"

    Examples:
      | email           |
      |                 |
      | not-an-email    |
      | a@@example.com  |
      | a b@example.com |
      | a@example       |

  @unit @REQ-11
  Scenario Outline: An invalid phone number is a ValidationError
    When a member is created with the phone number "<phone>"
    Then the result is a ValidationError on "phoneNumber"

    Examples:
      | phone   |
      |         |
      | call me |
      | 123     |

  @unit @REQ-12
  Scenario: A stored member with an invalid email and phone still loads
    Given a stored member row with the email "old-address" and the phone number "n/a"
    When the member is loaded from the database
    Then the member is returned with the email "old-address" and the phone number "n/a"

  @unit @REQ-13
  Scenario: The register handler requires the name writer
    Given the register member command handler type
    When its constructor parameters are listed
    Then the IMemberNameWriter parameter is not nullable and has no default value

  @unit @REQ-16
  Scenario: The host does not start without a name writer
    Given the Tool Library host has no IMemberNameWriter registration
    When the host is built and started
    Then the start fails

  @unit @REQ-14
  Scenario: Each unit of work defines the rollback
    Given the ISqlUnitOfWork interface
    When the method RollbackAsync is read
    Then it has no default implementation

  @unit @REQ-15
  Scenario: The docker init script gives the old columns defaults
    Given the docker init script of the Tool Library
    When it is read
    Then it sets defaults on the Members columns FirstName, MiddleName, LastName, Age and Address
    And it does so with statements that can run more than once
