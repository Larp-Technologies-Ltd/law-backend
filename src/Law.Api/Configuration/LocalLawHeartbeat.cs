using Law.Application.Bridge;
using Law.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Law.Api.Configuration;

internal sealed class LocalLawHeartbeat(IServiceScopeFactory scopes, AgentNetwork network,
    BridgePolicy policy, ILogger<LocalLawHeartbeat> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!policy.Targets.ContainsKey("law"))
            throw new InvalidOperationException("LocalLawHeartbeat requires a configured law agent.");
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (await db.Database.CanConnectAsync(stoppingToken))
                network.Heartbeat("law", stoppingToken);
            else
                log.LogWarning("Local law heartbeat skipped: database unavailable.");
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
