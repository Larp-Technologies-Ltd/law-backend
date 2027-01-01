using Law.Application.Bridge;

namespace Law.Api.Configuration;

internal sealed class ConsentCleanup(AgentNetwork network, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            network.PurgeExpired();
    }
}
