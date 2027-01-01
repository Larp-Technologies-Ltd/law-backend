namespace Law.Application.Bridge;

public sealed record ConsentRequest(Guid Id, string Action, string Description, string Type,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? Origin, string Agent, DateTimeOffset ExpiresAt);
public sealed record ConsentReceipt(string Decision, ConsentRequest Request);
public enum ConsentResult { Success, NotFound, Conflict, Full }

public interface IConsentStore
{
    Task<(ConsentResult Result, ConsentRequest? Request)> CreateAsync(string owner, string agent,
        string action, string description, string type, string? origin, CancellationToken ct);
    Task<IReadOnlyList<ConsentRequest>> PendingAsync(string owner, CancellationToken ct);
    Task<ConsentResult> DecideAsync(string owner, Guid id, string decision, CancellationToken ct);
    Task<(ConsentResult Result, ConsentReceipt? Receipt)> ConsumeAsync(string agent, Guid id, CancellationToken ct);
    Task<int> PurgeExpiredAsync(CancellationToken ct);
}
