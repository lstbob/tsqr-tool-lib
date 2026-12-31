using TSQR.Common.Messaging;

namespace TSQR.ToolLibrary.Application.IntegrationEvents.Inbound;

[IntegrationEventName("UserRegistered")]
public sealed record UserRegistered(Guid UserId, string Email, string FullName) : IntegrationEvent;
