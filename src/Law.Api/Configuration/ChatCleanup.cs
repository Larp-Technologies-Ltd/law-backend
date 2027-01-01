using Law.Application.Chats;

namespace Law.Api.Configuration;

internal sealed class ChatCleanup(IServiceScopeFactory scopes, TimeProvider clock, ILogger<ChatCleanup> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5), clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<IChatStore>();
                var cutoff = clock.GetUtcNow();
                while (await store.PurgeAsync(cutoff, stoppingToken) == 500)
                    stoppingToken.ThrowIfCancellationRequested();
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(error, "Expired chat cleanup failed; retrying on the next interval.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
