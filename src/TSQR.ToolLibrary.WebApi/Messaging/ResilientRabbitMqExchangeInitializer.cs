using TSQR.Common.Messaging.RabbitMq;

namespace TSQR.ToolLibrary.WebApi.Messaging;

public sealed class ResilientRabbitMqExchangeInitializer(
    RabbitMqPublishChannel channel,
    ILogger<ResilientRabbitMqExchangeInitializer> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await channel.EnsureExchangeAsync(stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "RabbitMQ is unavailable; retrying exchange declaration in {Delay}", RetryDelay);
                await Task.Delay(RetryDelay, stoppingToken);
            }
        }
    }
}
