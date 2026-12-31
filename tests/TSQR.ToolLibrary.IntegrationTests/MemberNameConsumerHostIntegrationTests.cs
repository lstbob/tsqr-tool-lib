using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TSQR.Common.Messaging;
using TSQR.Common.Messaging.RabbitMq;
using TSQR.ToolLibrary.Application.IntegrationEvents.Inbound;
using TSQR.ToolLibrary.IntegrationTests.Support;
using TSQR.ToolLibrary.WebApi.Messaging;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class MemberNameConsumerHostIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public void With_a_broker_host_the_name_handlers_and_the_inbox_resolve_and_the_resilient_consumer_is_hosted()
    {
        using var scope = Factory.Services.CreateScope();
        var provider = scope.ServiceProvider;

        Assert.NotNull(provider.GetRequiredService<IIntegrationEventHandler<UserRegistered>>());
        Assert.NotNull(provider.GetRequiredService<IIntegrationEventHandler<UserNameChanged>>());
        Assert.NotNull(provider.GetRequiredService<IInboxStore>());
        Assert.NotNull(provider.GetRequiredService<IInboxUnitOfWork>());

        var hosted = Factory.Services.GetServices<IHostedService>().Select(service => service.GetType()).ToList();
        Assert.Contains(typeof(ResilientIntegrationEventConsumer), hosted);
        Assert.DoesNotContain(typeof(IntegrationEventConsumerService), hosted);
    }

    [Fact]
    public async Task Without_a_broker_host_no_consumer_and_no_name_handler_is_registered()
    {
        var previous = Environment.GetEnvironmentVariable("RabbitMq__Host");
        Environment.SetEnvironmentVariable("RabbitMq__Host", "");
        try
        {
            await using var factory = new ToolLibraryApiFactory();
            _ = factory.Server;

            var hosted = factory.Services.GetServices<IHostedService>().Select(service => service.GetType()).ToList();
            Assert.DoesNotContain(typeof(ResilientIntegrationEventConsumer), hosted);
            Assert.DoesNotContain(typeof(IntegrationEventConsumerService), hosted);
            using var scope = factory.Services.CreateScope();
            Assert.Null(scope.ServiceProvider.GetService<IIntegrationEventHandler<UserRegistered>>());
            Assert.Null(scope.ServiceProvider.GetService<IIntegrationEventHandler<UserNameChanged>>());
        }
        finally
        {
            Environment.SetEnvironmentVariable("RabbitMq__Host", previous);
        }
    }
}
