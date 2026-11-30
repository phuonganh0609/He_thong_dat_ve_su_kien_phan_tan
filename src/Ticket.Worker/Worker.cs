using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

internal sealed class Worker(ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Booking Worker is running.");
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }
}
