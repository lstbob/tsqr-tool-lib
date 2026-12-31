using TSQR.Common.Messaging;

namespace TSQR.ToolLibrary.Application.IntegrationEvents.Inbound;

[IntegrationEventName("UserNameChanged")]
public sealed record UserNameChanged(Guid UserId, string FullName, int NameVersion) : IntegrationEvent;
