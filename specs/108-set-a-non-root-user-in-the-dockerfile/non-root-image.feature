Feature: Tool Library image runs as a non-root user

  @unit @REQ-1
  Scenario: The runtime stage of the Dockerfile sets the built-in app user
    Given the Dockerfile of the Tool Library
    When I read the runtime stage
    Then the runtime stage sets the user to the built-in app user before the entrypoint
    And the runtime stage does not set the user to root

  @unit @REQ-1
  Scenario: The build stage of the Dockerfile has no user change
    Given the Dockerfile of the Tool Library
    When I read the build stage
    Then the build stage has no user instruction

  @api @REQ-2 @REQ-3
  Scenario: The service answers on its health endpoint while it runs as a non-root user
    Given the Tool Library image runs without root in the e2e stack
    When I send a GET request to "/api/health"
    Then the response status is 200
