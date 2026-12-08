@e2e
Feature: Storing the member access request
  A member's access request is kept with the member, so an admin can approve it later.

  @unit @REQ-1
  Scenario: Saving a member that requested access writes the request columns
    Given a member that has requested access with picture identification reference "PIC-42"
    When the member is prepared for saving
    Then the saved values contain the access request status Pending
    And the saved values contain the identification type PictureIdentification
    And the saved values contain the identification reference "PIC-42"

  @unit @REQ-2
  Scenario: Loading a member with a stored access request restores it
    Given a stored member row with access request status Pending, identification type VideoIdentification and reference "VID-7"
    When the member is loaded
    Then the member access request status is Pending
    And the member identification is VideoIdentification with reference "VID-7"

  @unit @REQ-5
  Scenario: Loading a member without identification columns gives no identification
    Given a stored member row with access request status NotSet and no identification
    When the member is loaded
    Then the member access request status is NotSet
    And the member has no identification

  @api @REQ-1 @REQ-2 @REQ-3
  Scenario: An admin approves a request after the member was loaded again
    Given a registered member who is not verified
    And a registered admin member
    When the member requests access with picture identification reference "PIC-42"
    And an admin with permission members.manage approves the access of the member
    Then the approve call answers 200
    And the member is verified
    And the stored access request status of the member is Approved

  @api @REQ-4
  Scenario: The member detail shows the pending access request
    Given a registered member who is not verified
    When the member requests access with video identification reference "VID-7"
    And the member detail is requested
    Then the member detail has accessRequestStatus 1

  @api @REQ-4
  Scenario: The member detail of a member without a request shows status 0
    Given a registered member who is not verified
    When the member detail is requested
    Then the member detail has accessRequestStatus 0

  @api @REQ-2
  Scenario: A second request while the first is pending is rejected
    Given a registered member who is not verified
    And the member has requested access
    When the member requests access again
    Then the request answers 400 with the message "Access request is already pending."

  @unit @REQ-6
  Scenario: The docker init script matches the deploy migration
    Given the docker init script and the deploy migration 32
    When the Members table definition is read
    Then it has the column AccessRequestStatus INTEGER NOT NULL DEFAULT 0
    And it has the column IdentificationType INTEGER that allows NULL
    And it has the column IdentificationReference VARCHAR(200) that allows NULL
    And it has the checks CK_Members_AccessRequestStatus and CK_Members_IdentificationType
