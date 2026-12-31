using Law.Api.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Law.Api.IntegrationTests;

public sealed class BridgeCleanupTests
{
    [Fact]
    public async Task ScopeCreationFailure_WithWarningsDisabled_DoesNotFaultService()
    {
        var scopes = new ThrowingScopeFactory();
        using var cleanup = new BridgeCleanup(scopes, TimeProvider.System, NullLogger<BridgeCleanup>.Instance);
        await cleanup.StartAsync(CancellationToken.None);
        await scopes.Attempted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await cleanup.StopAsync(CancellationToken.None);

        Assert.True(cleanup.ExecuteTask!.IsCompleted);
        Assert.False(cleanup.ExecuteTask.IsFaulted);
    }

    private sealed class ThrowingScopeFactory : IServiceScopeFactory
    {
        public TaskCompletionSource Attempted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IServiceScope CreateScope()
        {
            Attempted.TrySetResult();
            throw new InvalidOperationException("scope unavailable");
        }
    }
}
