# Requirements

- REQ-1 (ubiquitous): The Tool Library service shall register the RabbitMQ transport from TSQR.Common.Messaging.RabbitMq with AddTsqrRabbitMqTransport as its integration event transport.
- REQ-2 (ubiquitous): The Tool Library service shall not contain the LoggingIntegrationEventTransport class or register it as a transport.
- REQ-3 (ubiquitous): The Tool Library service shall reference the package TSQR.Common.Messaging.RabbitMq in the WebApi project.
- REQ-4 (unwanted): If the integration event transport fails to publish an outbox message, then the Tool Library service shall keep the message pending in the outbox and record the failure.
- REQ-5 (event): When the integration event transport publishes a pending outbox message after an earlier failure, the Tool Library service shall mark the message as processed.
