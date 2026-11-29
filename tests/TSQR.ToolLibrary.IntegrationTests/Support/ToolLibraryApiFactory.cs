using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TSQR.ToolLibrary.Domain;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;
using TSQR.ToolLibrary.WebApi.Controllers;

namespace TSQR.ToolLibrary.IntegrationTests.Support;

public sealed class ToolLibraryApiFactory : WebApplicationFactory<ToolsController>
{
    public ConcurrentWriteHook WriteHook { get; } = new();

    public HttpClient CreateAuthorizedClient(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IRepository<Tool, ToolId>>();
            services.AddSingleton(WriteHook);
            services.AddScoped<IRepository<Tool, ToolId>>(sp => new StaleReadToolRepository(
                sp.GetRequiredService<IToolRepository>(),
                sp.GetRequiredService<IDbConnectionFactory>(),
                sp.GetRequiredService<ConcurrentWriteHook>()));
        });
    }
}
