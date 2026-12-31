namespace Law.Application.Bridge;

public sealed record Brief(Guid Id, Guid ThreadId, string Sender, string Recipient,
    string Summary, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

public sealed record BridgePolicy(IReadOnlyDictionary<string, string[]> Targets, int RetentionHours);
