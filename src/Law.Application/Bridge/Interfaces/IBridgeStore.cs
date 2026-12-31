namespace Law.Application.Bridge;

public interface IBridgeStore
{
    Task<Brief?> SendAsync(Brief message, CancellationToken ct);
    Task<IReadOnlyList<Brief>> InboxAsync(string recipient, DateTimeOffset now, CancellationToken ct);
    Task<Brief?> FindAsync(string recipient, Guid id, DateTimeOffset now, CancellationToken ct);
    Task<bool> AckAsync(string recipient, Guid id, DateTimeOffset now, CancellationToken ct);
    Task<int> PurgeAsync(DateTimeOffset now, CancellationToken ct);
}
