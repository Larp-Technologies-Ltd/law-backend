using System.Text.Json;

namespace Law.Application.Chats;

public sealed record AgentVersion(string Id, string Provider, string Model, string Tools);
public sealed record ChatContextTurn(string Question, string Answer);

public sealed record ChatSummary(
    Guid Id,
    string Title,
    string AgentId,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    int TurnCount);

public sealed record ChatTurn(int Number, string Question, string Answer, DateTimeOffset CreatedAt)
{
    public JsonElement? Response { get; init; }
}
