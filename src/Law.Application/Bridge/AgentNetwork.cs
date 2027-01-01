namespace Law.Application.Bridge;

public sealed record ConsentRequest(Guid Id, string Action, string Description, string Type,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? Origin, string Agent, DateTimeOffset ExpiresAt);
public sealed record ConsentReceipt(string Decision, ConsentRequest Request);
public enum ConsentResult { Success, NotFound, Conflict, Full }
public sealed record NetworkSnapshot(bool HasHeartbeat, bool Stale, bool RouterAlive, int AgentCount);

// All state transitions, including expiry and replay checks, share one lock.
public sealed class AgentNetwork(TimeProvider clock)
{
    private const int Limit = 1000;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan HeartbeatLifetime = TimeSpan.FromSeconds(90);
    private readonly Lock gate = new();
    private readonly Dictionary<string, DateTimeOffset> heartbeats = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, Entry> consents = new();
    private sealed class Entry(ConsentRequest request, string owner)
    {
        public ConsentRequest Request { get; } = request;
        public string Owner { get; } = owner;
        public string? Decision { get; set; }
        public bool Consumed { get; set; }
    }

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

    public (ConsentResult Result, ConsentRequest? Request) Create(string owner, string agent,
        string action, string description, string type, string? origin, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            ct.ThrowIfCancellationRequested();
            var now = clock.GetUtcNow();
            Cleanup(now);
            if (consents.Count >= Limit) return (ConsentResult.Full, null);
            var request = new ConsentRequest(Guid.NewGuid(), action, description, type, origin, agent, now + Lifetime);
            consents.Add(request.Id, new Entry(request, owner));
            return (ConsentResult.Success, request);
        }
    }

    public IReadOnlyList<ConsentRequest> Pending(string owner, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            Cleanup(clock.GetUtcNow());
            return consents.Values.Where(x => x.Owner == owner && x.Decision is null)
                .Select(x => x.Request).OrderBy(x => x.ExpiresAt).ThenBy(x => x.Id).ToArray();
        }
    }

    public ConsentResult Decide(string owner, Guid id, string decision, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            ct.ThrowIfCancellationRequested();
            Cleanup(clock.GetUtcNow());
            if (!consents.TryGetValue(id, out var entry) || entry.Owner != owner) return ConsentResult.NotFound;
            if (entry.Decision is not null) return ConsentResult.Conflict;
            entry.Decision = decision;
            return ConsentResult.Success;
        }
    }

    public (ConsentResult Result, ConsentReceipt? Receipt) Consume(string agent, Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            ct.ThrowIfCancellationRequested();
            Cleanup(clock.GetUtcNow());
            if (!consents.TryGetValue(id, out var entry) || entry.Request.Agent != agent)
                return (ConsentResult.NotFound, null);
            if (entry.Decision is null || entry.Consumed) return (ConsentResult.Conflict, null);
            entry.Consumed = true;
            return (ConsentResult.Success, new(entry.Decision, entry.Request));
        }
    }

    public int PurgeExpired()
    {
        lock (gate)
        {
            var before = consents.Count;
            Cleanup(clock.GetUtcNow());
            return before - consents.Count;
        }
    }

    private void Cleanup(DateTimeOffset now)
    {
        foreach (var id in consents.Where(x => x.Value.Request.ExpiresAt <= now).Select(x => x.Key).ToArray())
            consents.Remove(id);
    }
}
