using TSQR.Common.Messaging;
using TSQR.ToolLibrary.Application.IntegrationEvents.Inbound;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class IntegrationEventNameTests
{
    [Fact]
    public void UserRegistered_HasTheStableEventName() =>
        Assert.Equal("UserRegistered", IntegrationEventNames.For<UserRegistered>());

    [Fact]
    public void UserNameChanged_HasTheStableEventName() =>
        Assert.Equal("UserNameChanged", IntegrationEventNames.For<UserNameChanged>());
}
