using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using TSQR.Common.Messaging.RabbitMq;
using TSQR.ToolLibrary.Application.IntegrationEvents.Inbound;
using TSQR.ToolLibrary.Application.Member.Names;
using TSQR.ToolLibrary.WebApi.Messaging;

namespace TSQR.ToolLibrary.Domain.UnitTests;

public class ResilientIntegrationEventConsumerTests
{
    [Fact]
    public async Task TheConsumerKeepsTheHostAliveAndStopsOnCancellationWhenTheBrokerIsUnreachable()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RabbitMq:Host"] = "127.0.0.1",
            ["RabbitMq:Port"] = "1",
            ["RabbitMq:User"] = "guest",
            ["RabbitMq:Password"] = "guest",
            ["RabbitMq:Consumer:ServiceName"] = "tsqr-tool-lib",
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddTsqrRabbitMqTransport(configuration);
        services.AddTsqrIntegrationEventConsumer(configuration);
        services.AddIntegrationEventHandler<UserRegistered, UserRegisteredHandler>();
        services.AddIntegrationEventHandler<UserNameChanged, UserNameChangedHandler>();
        using var provider = services.BuildServiceProvider();
        using var consumer = new ResilientIntegrationEventConsumer(provider, NullLogger<ResilientIntegrationEventConsumer>.Instance);

        await consumer.StartAsync(CancellationToken.None);
        await Task.Delay(TimeSpan.FromSeconds(1));

        Assert.NotNull(consumer.ExecuteTask);
        Assert.False(consumer.ExecuteTask.IsCompleted);

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await consumer.StopAsync(stop.Token);

        Assert.True(consumer.ExecuteTask.IsCompleted);
    }
}
