using System.Net;
using Microsoft.Extensions.DependencyInjection;
using TSQR.Common.Messaging;
using TSQR.ToolLibrary.IntegrationTests.Support;

namespace TSQR.ToolLibrary.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class StartupIntegrationTests(ToolLibraryApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Ready_endpoint_reports_healthy_after_init_scripts()
    {
        using var client = Factory.CreateClient();

        var response = await client.GetAsync("/api/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Host_starts_with_a_broker_transport_and_reports_ready_while_rabbitmq_is_unreachable()
    {
        using var client = Factory.CreateClient();

        using var scope = Factory.Services.CreateScope();
        var transport = scope.ServiceProvider.GetRequiredService<IIntegrationEventTransport>();
        var response = await client.GetAsync("/api/health/ready");

        Assert.NotEqual("LoggingIntegrationEventTransport", transport.GetType().Name);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
