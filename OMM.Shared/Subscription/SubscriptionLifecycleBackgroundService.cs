using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace OMM.Shared.Subscription;

public sealed class SubscriptionLifecycleBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<SubscriptionLifecycleBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Initial delay on startup to allow app to finish initializing
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<ISubscriptionLifecycleProcessor>();
                await processor.ProcessLifecycleAsync("Scheduled", cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (SubscriptionLifecycleJobAlreadyRunningException ex)
            {
                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation(
                        "Scheduled subscription lifecycle run skipped because job {CorrelationId} is already running (started at {StartedAt}).",
                        ex.CorrelationId,
                        ex.StartedAt);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unhandled error during scheduled subscription lifecycle processing.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}

