using Law.Application.AIGateway;
using Law.Application.Chats;
using Law.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Law.Api.IntegrationTests;

public sealed class ChatHistoryTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public async Task MessagesAsync_UsesLastEightPairsAtSnapshot_NotLaterAppends(int count)
    {
        using var scope = fixture.Services.CreateScope();
        var store = new ChatStore(scope.ServiceProvider.GetRequiredService<AppDbContext>());
        var agent = new AgentVersion(new string('c', 64), "stub", "local", "documents,articles");
        var chats = new ChatService(store, new ChatPolicy(agent, 7), TimeProvider.System);
        var owner = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        var chat = await chats.CreateAsync(owner, "Snapshot", default);
        var history = new List<AIMessage>();
        for (var i = 0; i < count; i++)
        {
            Assert.True(await store.AppendAsync(owner, chat.Id, i, $"Q{i}", $"A{i}", DateTimeOffset.UtcNow, default));
            history.Add(new AIMessage("user", $"Q{i}"));
            history.Add(new AIMessage("assistant", $"A{i}"));
        }

        var snapshot = Assert.IsType<ChatSummary>(await chats.GetAsync(owner, chat.Id, default));
        Assert.Equal(count, snapshot.TurnCount);
        Assert.True(await store.AppendAsync(owner, chat.Id, count, "Later", "Hidden", DateTimeOffset.UtcNow, default));

        var messages = await chats.MessagesAsync(owner, snapshot, "Current", true, default);
        Assert.Equal(history.TakeLast(16).Append(new AIMessage("user", "Current")), messages);
        Assert.True(await chats.DeleteAsync(owner, chat.Id, default));
    }
}
