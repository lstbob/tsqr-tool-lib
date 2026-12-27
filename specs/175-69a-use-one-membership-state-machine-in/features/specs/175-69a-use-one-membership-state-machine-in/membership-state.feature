Feature: One membership state machine in Member
  A member has one guarded membership state. Banned is terminal.

  @unit @REQ-1
  Scenario: A new member starts as an Applicant
    When a member is created with the status Active
    Then the membership state is Applicant

  @unit @REQ-2
  Scenario: Verifying an Applicant
    Given an Applicant member
    When an administrator verifies the member
    Then the membership state is Verified
    And one MemberVerifiedEvent is raised

  @unit @REQ-3
  Scenario: Activating a Verified member
    Given a Verified member
    When the member is activated
    Then the membership state is Active

  @unit @REQ-4
  Scenario: Suspending an Active member
    Given an Active member
    When the member is suspended
    Then the membership state is Suspended

  @unit @REQ-5
  Scenario: Reinstating a Suspended member
    Given a Suspended member
    When the member is reinstated
    Then the membership state is Active

  @unit @REQ-6
  Scenario Outline: Banning a member that is not Banned
    Given a member in the state <state>
    When the member is banned
    Then the membership state is Banned

    Examples:
      | state     |
      | Applicant |
      | Verified  |
      | Active    |
      | Suspended |

  @unit @REQ-7
  Scenario Outline: A transition the state does not allow is rejected
    Given a member in the state <state>
    When the member is asked to <transition>
    Then the result is a DomainError
    And the membership state is still <state>
    And no domain event is raised

    Examples:
      | state     | transition |
      | Applicant | activate   |
      | Applicant | suspend    |
      | Applicant | reinstate  |
      | Verified  | verify     |
      | Verified  | suspend    |
      | Verified  | reinstate  |
      | Active    | verify     |
      | Active    | activate   |
      | Active    | reinstate  |
      | Suspended | verify     |
      | Suspended | activate   |
      | Suspended | suspend    |

  @unit @REQ-8
  Scenario Outline: A Banned member rejects every transition
    Given a Banned member
    When the member is asked to <transition>
    Then the result is a DomainError
    And the membership state is still Banned

    Examples:
      | transition     |
      | verify         |
      | activate       |
      | suspend        |
      | reinstate      |
      | ban            |
      | request access |
      | approve access |
      | deny access    |

  @unit @REQ-9
  Scenario Outline: Only an Active member can borrow
    Given a member in the state <state>
    When the borrowing eligibility is checked
    Then the result is <outcome>

    Examples:
      | state     | outcome     |
      | Applicant | a DomainError |
      | Verified  | a DomainError |
      | Suspended | a DomainError |
      | Banned    | a DomainError |
      | Active    | a success   |

  @unit @REQ-10
  Scenario: Approving a pending access request
    Given an Applicant member with a pending access request
    When an administrator approves the access request
    Then the membership state is Active
    And the access request status is Approved

  @unit @REQ-11
  Scenario Outline: The state is derived from the stored columns
    When a member is loaded with Status <status> and IsVerified <verified>
    Then the membership state is <state>

    Examples:
      | status    | verified | state     |
      | Active    | false    | Applicant |
      | NotSet    | true     | Verified  |
      | Active    | true     | Active    |
      | Suspended | true     | Suspended |
      | Banned    | true     | Banned    |
      | Banned    | false    | Banned    |

  @unit @REQ-12
  Scenario Outline: A row with an invalid combination gives no extra rights
    When a member is loaded with Status <status> and IsVerified <verified>
    Then the membership state is <state>
    And the member is not eligible to borrow

    Examples:
      | status    | verified | state     |
      | Suspended | false    | Applicant |
      | NotSet    | false    | Applicant |

  @unit @REQ-13
  Scenario Outline: The state is written to the columns
    Given a member in the state <state>
    When the member is saved
    Then the Status column is <status>
    And the IsVerified column is <verified>

    Examples:
      | state     | status    | verified |
      | Applicant | Active    | false    |
      | Verified  | NotSet    | true     |
      | Active    | Active    | true     |
      | Suspended | Suspended | true     |
      | Banned    | Banned    | true     |

  @unit @REQ-14
  Scenario: Transitions do not change the person data
    Given an Active member named "Alice Smith" at "1 Main St"
    When the member is suspended and reinstated and banned
    Then the first name, middle name, last name, age, address, email and phone number are unchanged

  @unit @REQ-15
  Scenario: A new member cannot start Suspended
    When a member is created with the status Suspended
    Then the result is a ValidationError
