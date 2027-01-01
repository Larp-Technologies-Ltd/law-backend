namespace Law.Application.Bridge;

public sealed record NetworkSnapshot(bool HasHeartbeat, bool Stale, bool RouterAlive, int AgentCount);

public sealed class AgentNetwork(TimeProvider clock)
{
    private static readonly TimeSpan HeartbeatLifetime = TimeSpan.FromSeconds(90);
    private readonly Lock gate = new();
    private readonly Dictionary<string, DateTimeOffset> heartbeats = new(StringComparer.Ordinal);

    public void Heartbeat(string agent, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            ct.ThrowIfCancellationRequested();
            heartbeats[agent] = clock.GetUtcNow();
        }
    }

    public NetworkSnapshot Status(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            var now = clock.GetUtcNow();
            bool Alive(DateTimeOffset time) => now - time < HeartbeatLifetime;
            var routerSeen = heartbeats.TryGetValue("orchestrator", out var router);
            var routerAlive = routerSeen && Alive(router);
            var agents = heartbeats.Count(x => x.Key != "orchestrator" && Alive(x.Value));
            var agentSeen = heartbeats.Count > (routerSeen ? 1 : 0);
            var stale = (routerSeen && !routerAlive) || (agentSeen && agents == 0);
            return new(heartbeats.Count > 0, stale, routerAlive, agents);
        }
    }
}
