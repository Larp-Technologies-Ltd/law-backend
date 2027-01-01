using Law.Application.AIGateway;
using Law.Application.Library;

namespace Law.Application.Chats;

public sealed record ChatPolicy(AgentVersion Agent, int RetentionDays);
public sealed record ChatDetail(ChatSummary Chat, IReadOnlyList<ChatTurn> Turns);

public sealed class ChatService(IChatStore store, ChatPolicy policy, TimeProvider clock)
{
    public AgentVersion Agent => policy.Agent;

    public Task<ChatSummary> CreateAsync(string owner, string title, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return store.CreateAsync(owner, title, Agent, now, now.AddDays(policy.RetentionDays), ct);
    }

    public Task<IReadOnlyList<ChatSummary>> ListAsync(string owner, Pagination page, CancellationToken ct) =>
        store.ListAsync(owner, clock.GetUtcNow(), page.Offset, page.PageSize, ct);

    public async Task<ChatDetail?> ReadAsync(string owner, Guid id, Pagination page, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var chat = await store.GetAsync(owner, id, now, ct);
        if (chat is null)
            return null;
        // Only append and whole-chat deletion are supported. Freeze the page at the observed turn count.
        var count = Math.Clamp(chat.TurnCount - page.Offset, 0, page.PageSize);
        if (count == 0)
            return new(chat, []);
        var turns = await store.TurnsAsync(owner, id, now, page.Offset, count, ct);
        if (turns.Count != count)
            return null;
        return new(chat, turns);
    }

    public Task<bool> DeleteAsync(string owner, Guid id, CancellationToken ct) =>
        store.DeleteAsync(owner, id, clock.GetUtcNow(), ct);

    public Task<ChatSummary?> GetAsync(string owner, Guid id, CancellationToken ct) =>
        store.GetAsync(owner, id, clock.GetUtcNow(), ct);

    public async Task<IReadOnlyList<AIMessage>> MessagesAsync(string owner, ChatSummary chat,
        string question, bool includeHistory, CancellationToken ct)
    {
        var messages = new List<AIMessage>();
        if (includeHistory && chat.TurnCount > 0)
        {
            const int maxTurns = 8;
            var turns = await store.ContextAsync(owner, chat.Id, clock.GetUtcNow(),
                chat.TurnCount, maxTurns, ct);
            var budget = AIRequest.MaxTotalContentLength - question.Length;
            foreach (var turn in turns)
            {
                budget -= turn.Question.Length + turn.Answer.Length;
                if (budget < 0)
                    break;
                messages.Add(new("assistant", turn.Answer));
                messages.Add(new("user", turn.Question));
            }
            messages.Reverse();
        }
        messages.Add(new("user", question));
        return messages;
    }

    public Task<bool> AppendAsync(string owner, ChatSummary chat, string question, string answer, CancellationToken ct) =>
        store.AppendAsync(owner, chat.Id, chat.TurnCount, question, answer, clock.GetUtcNow(), ct);

    public Task<bool> AppendAsync(string owner, ChatSummary chat, string question, string answer,
        string responseJson, CancellationToken ct) =>
        store.AppendAsync(owner, chat.Id, chat.TurnCount, question, answer, responseJson, clock.GetUtcNow(), ct);
}
