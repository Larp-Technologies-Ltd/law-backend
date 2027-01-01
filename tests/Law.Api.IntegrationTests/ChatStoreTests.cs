using System.Text.Json;
using Law.Application.Chats;
using Law.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Law.Api.IntegrationTests;

public sealed class ChatStoreTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    private static readonly string Owner = new('a', 64);
    private static readonly string Other = new('b', 64);
    private static readonly AgentVersion Agent = new(new string('c', 64), "stub", "local", "documents,articles");
    private static readonly DateTimeOffset Now = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Expires = Now.AddDays(1);

    [Fact]
    public async Task TurnsAsync_MixedHistory_PreservesResponseOnlyForMatchingPair()
    {
        await ResetAsync();
        using var scope = fixture.Services.CreateScope();
        IChatStore store = Store(scope);
        var chat = await store.CreateAsync(Owner, "Mixed", Agent, Now, Expires, default);
        const string json = """
            {"choices":[{"message":{"content":"A2"}}],"sources":[{"title":"Code"}],
             "claims":[{"text":"A2","citationIds":["12345678-1234-1234-1234-123456789012"]}],"disclaimer":"Notice"}
            """;
        Assert.True(await store.AppendAsync(Owner, chat.Id, 0, "Q1", "A1", Now, default));
        Assert.True(await store.AppendAsync(Owner, chat.Id, 1, "Q2", "A2", json, Now, default));
        Assert.False(await store.AppendAsync(Owner, chat.Id, 1, "stale", "ignored", "{}", Now, default));

        var turns = await store.TurnsAsync(Owner, chat.Id, Now, 0, 10, default);
        Assert.Equal(2, turns.Count);
        Assert.Null(turns[0].Response);
        var response = Assert.IsType<JsonElement>(turns[1].Response);
        Assert.True(JsonElement.DeepEquals(JsonSerializer.Deserialize<JsonElement>(json), response));
    }

    [Fact]
    public async Task AppendAsync_ConcurrentWritersWithSameCount_PersistsOnlyWinningPair()
    {
        await ResetAsync();
        using var reader = fixture.Services.CreateScope();
        var store = Store(reader);
        var chat = await store.CreateAsync(Owner, "Dispute", Agent, Now, Expires, default);
        using var first = fixture.Services.CreateScope();
        using var second = fixture.Services.CreateScope();

        var results = await Task.WhenAll(
            Store(first).AppendAsync(Owner, chat.Id, 0, "Q1", "A1", Now, default),
            Store(second).AppendAsync(Owner, chat.Id, 0, "Q2", "A2", Now, default));

        Assert.NotEqual(results[0], results[1]);
        var winner = results[0] ? 1 : 2;
        Assert.Equal(chat with { TurnCount = 1 }, await store.GetAsync(Owner, chat.Id, Now, default));
        var turn = Assert.Single(await store.TurnsAsync(Owner, chat.Id, Now, 0, 10, default));
        Assert.Equal(new ChatTurn(1, $"Q{winner}", $"A{winner}", Now), turn);
        Assert.False(await store.AppendAsync(Owner, chat.Id, 0, "stale", "ignored", Now, default));
        Assert.True(await store.AppendAsync(Owner, chat.Id, 1, "next", "answer", Now.AddMinutes(1), default));
        Assert.Equal(turn, Assert.Single(await store.TurnsAsync(Owner, chat.Id, Expires.AddSeconds(-1), 0, 1, default)));
        Assert.Equal(new ChatTurn(2, "next", "answer", Now.AddMinutes(1)),
            Assert.Single(await store.TurnsAsync(Owner, chat.Id, Now.AddMinutes(1), 1, 1, default)));
    }

    [Fact]
    public async Task OtherOwner_CannotReadAppendOrDelete_AndOwnerCanDeleteOnce()
    {
        await ResetAsync();
        using var scope = fixture.Services.CreateScope();
        var store = Store(scope);
        Assert.Empty(await store.ListAsync(Owner, Now, 0, 10, default));
        var chat = await store.CreateAsync(Owner, "Private", Agent, Now, Expires, default);
        Assert.NotEqual(Guid.Empty, chat.Id);
        Assert.Equal(new ChatSummary(chat.Id, "Private", Agent.Id, Now, Expires, 0), chat);
        Assert.True(await store.AppendAsync(Owner, chat.Id, 0, "question", "answer", Now, default));

        Assert.Empty(await store.ListAsync(Other, Now, 0, 10, default));
        Assert.Null(await store.GetAsync(Other, chat.Id, Now, default));
        Assert.Empty(await store.TurnsAsync(Other, chat.Id, Now, 0, 10, default));
        Assert.False(await store.AppendAsync(Other, chat.Id, 1, "foreign", "answer", Now, default));
        Assert.False(await store.DeleteAsync(Other, chat.Id, Now, default));
        Assert.Equal(chat with { TurnCount = 1 }, Assert.Single(await store.ListAsync(Owner, Now, 0, 10, default)));
        Assert.Single(await store.TurnsAsync(Owner, chat.Id, Now, 0, 10, default));

        Assert.True(await store.DeleteAsync(Owner, chat.Id, Now, default));
        Assert.False(await store.DeleteAsync(Owner, chat.Id, Now, default));
        Assert.Null(await store.GetAsync(Owner, chat.Id, Now, default));
        Assert.Empty(await store.TurnsAsync(Owner, chat.Id, Now, 0, 10, default));
        Assert.False(await store.AppendAsync(Owner, chat.Id, 0, "missing", "answer", Now, default));
    }

    [Fact]
    public async Task ExactExpiry_BlocksAccessBeforePurge_AndPurgeRemovesOnlyExpiredChatAndTurns()
    {
        await ResetAsync();
        using var scope = fixture.Services.CreateScope();
        var store = Store(scope);
        var chat = await store.CreateAsync(Owner, "Old", Agent, Now, Expires, default);
        var live = await store.CreateAsync(Other, "Live", Agent, Now, Expires.AddSeconds(1), default);
        var before = Expires.AddMilliseconds(-1);
        Assert.True(await store.AppendAsync(Owner, chat.Id, 0, "old", "answer", before, default));
        Assert.True(await store.AppendAsync(Other, live.Id, 0, "live", "answer", before, default));
        Assert.Equal(0, await store.PurgeAsync(before, default));
        Assert.Equal(chat with { TurnCount = 1 }, await store.GetAsync(Owner, chat.Id, before, default));
        Assert.Single(await store.TurnsAsync(Owner, chat.Id, before, 0, 10, default));

        Assert.Empty(await store.ListAsync(Owner, Expires, 0, 10, default));
        Assert.Null(await store.GetAsync(Owner, chat.Id, Expires, default));
        Assert.Empty(await store.TurnsAsync(Owner, chat.Id, Expires, 0, 10, default));
        Assert.False(await store.AppendAsync(Owner, chat.Id, 1, "late", "answer", Expires, default));
        Assert.False(await store.DeleteAsync(Owner, chat.Id, Expires, default));

        Assert.Equal(1, await store.PurgeAsync(Expires, default));
        Assert.Equal(0, await store.PurgeAsync(Expires, default));
        Assert.Equal(live with { TurnCount = 1 }, await store.GetAsync(Other, live.Id, Expires, default));
        Assert.Equal("live", Assert.Single(await store.TurnsAsync(Other, live.Id, Expires, 0, 10, default)).Question);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1L, await db.Database.SqlQuery<long>($"""SELECT count(*) AS "Value" FROM "Chats" """).SingleAsync());
        Assert.Equal(1L, await db.Database.SqlQuery<long>($"""SELECT count(*) AS "Value" FROM "ChatTurns" """).SingleAsync());
    }

    private static ChatStore Store(IServiceScope scope) =>
        new ChatStore(scope.ServiceProvider.GetRequiredService<AppDbContext>());

    private Task ResetAsync() => fixture.SeedAsync(db => db.Database.ExecuteSqlRawAsync(
        """TRUNCATE TABLE "ChatTurns", "Chats", "AgentVersions";"""));
}
