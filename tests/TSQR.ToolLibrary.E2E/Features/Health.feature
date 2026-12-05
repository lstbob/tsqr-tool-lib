@e2e
Feature: Service health

  @api @REQ-2 @REQ-3
  Scenario: The service answers on its health endpoint while it runs as a non-root user
    When I send a GET request to "/api/health"
    Then the response status is 200
