namespace Law.Application.Chats;

public interface IChatStore
{
    Task<ChatSummary> CreateAsync(
        string owner, string title, AgentVersion agent, DateTimeOffset now, DateTimeOffset expires, CancellationToken ct);

    Task<IReadOnlyList<ChatSummary>> ListAsync(
        string owner, DateTimeOffset now, int offset, int limit, CancellationToken ct);

    Task<ChatSummary?> GetAsync(string owner, Guid id, DateTimeOffset now, CancellationToken ct);

    Task<IReadOnlyList<ChatTurn>> TurnsAsync(
        string owner, Guid id, DateTimeOffset now, int offset, int limit, CancellationToken ct);

    Task<IReadOnlyList<ChatContextTurn>> ContextAsync(
        string owner, Guid id, DateTimeOffset now, int throughNumber, int limit, CancellationToken ct);

    Task<bool> AppendAsync(
        string owner, Guid id, int expectedCount, string question, string answer, DateTimeOffset now, CancellationToken ct);

    Task<bool> AppendAsync(string owner, Guid id, int expectedCount, string question, string answer,
        string? responseJson, DateTimeOffset now, CancellationToken ct);

    Task<bool> DeleteAsync(string owner, Guid id, DateTimeOffset now, CancellationToken ct);

    Task<int> PurgeAsync(DateTimeOffset now, CancellationToken ct);
}
