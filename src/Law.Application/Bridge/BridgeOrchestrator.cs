namespace Law.Application.Bridge;

public enum DeliveryStatus { Sent, Invalid, Forbidden, Conflict }

public sealed class BridgeOrchestrator(IBridgeStore store, BridgePolicy policy, TimeProvider clock)
{
    public async Task<(DeliveryStatus Status, Brief? Message)> SendAsync(string sender, string? recipient,
        string? summary, Guid? threadId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(summary) || summary.Length > 2000 || threadId == Guid.Empty ||
            summary.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')))
            return (DeliveryStatus.Invalid, null);

        summary = summary.Trim();
        recipient = (recipient ?? "orchestrator").Trim();
        if (!policy.Targets.TryGetValue(sender, out var allowed) ||
            !allowed.Contains(recipient, StringComparer.Ordinal))
            return (DeliveryStatus.Forbidden, null);

        var now = clock.GetUtcNow();
        var message = new Brief(Guid.NewGuid(), threadId ?? Guid.NewGuid(), sender, recipient,
            summary.Trim(), now, now.AddHours(policy.RetentionHours));
        var saved = await store.SendAsync(message, ct);
        return saved is null ? (DeliveryStatus.Conflict, null) : (DeliveryStatus.Sent, saved);
    }

    public Task<IReadOnlyList<Brief>> InboxAsync(string agent, CancellationToken ct) =>
        store.InboxAsync(agent, clock.GetUtcNow(), ct);

    public Task<Brief?> FindAsync(string agent, Guid id, CancellationToken ct) =>
        store.FindAsync(agent, id, clock.GetUtcNow(), ct);

    public Task<bool> AckAsync(string agent, Guid id, CancellationToken ct) =>
        store.AckAsync(agent, id, clock.GetUtcNow(), ct);
}
