using TSQR.Common.Messaging.RabbitMq;

namespace TSQR.ToolLibrary.WebApi.Messaging;

public sealed class ResilientIntegrationEventConsumer(
    IServiceProvider services,
    ILogger<ResilientIntegrationEventConsumer> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var consumer = ActivatorUtilities.CreateInstance<IntegrationEventConsumerService>(services);
            try
            {
                await consumer.StartAsync(stoppingToken);
                try
                {
                    await Task.Delay(Timeout.Infinite, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                }

                await consumer.StopAsync(CancellationToken.None);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "RabbitMQ consumer could not start; retrying in {Delay}", RetryDelay);
                consumer.Dispose();
                await Task.Delay(RetryDelay, stoppingToken);
            }
        }
    }
}
