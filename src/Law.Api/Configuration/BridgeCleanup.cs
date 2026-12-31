using Law.Application.Bridge;
using Law.Infrastructure.Persistence;

namespace Law.Api.Configuration;

public sealed class BridgeCleanup(IServiceScopeFactory scopes, TimeProvider clock, ILogger<BridgeCleanup> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var removed = await scope.ServiceProvider.GetRequiredService<BridgeStore>()
                    .PurgeAsync(clock.GetUtcNow(), stoppingToken);
                if (removed > 0) logger.LogInformation("Removed {Count} expired agent briefs", removed);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception exc) when (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(exc, "Agent brief cleanup failed; expiry remains enforced on reads");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
