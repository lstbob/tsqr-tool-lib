Feature: Tool Library publishes integration events through RabbitMQ

  @unit @REQ-1
  Scenario: The RabbitMQ transport is registered at startup
    Given the Tool Library WebApi startup code
    When I read the transport registration
    Then it registers the transport with "AddTsqrRabbitMqTransport"

  @unit @REQ-2
  Scenario: The logging placeholder transport is gone
    Given the Tool Library WebApi startup code
    When I read the transport registration
    Then it does not register "LoggingIntegrationEventTransport"
    And the file "Messaging/LoggingIntegrationEventTransport.cs" does not exist

  @unit @REQ-3
  Scenario: The WebApi project references the RabbitMQ package
    Given the Tool Library WebApi project file
    When I read the package references
    Then it references the package "TSQR.Common.Messaging.RabbitMq"

  @unit @REQ-4
  Scenario: A message stays in the outbox while the broker is down
    Given an outbox message is pending
    And the integration event transport cannot reach the broker
    When the outbox publisher runs a pass
    Then the message is not marked as processed
    And the failure is recorded on the message

  @unit @REQ-5
  Scenario: A pending message goes out after the broker is back
    Given an outbox message is pending after a failed attempt
    And the integration event transport can reach the broker again
    When the outbox publisher runs a pass
    Then the message is published through the transport
    And the message is marked as processed
