using System.Text.Json;
using Law.Application.Chats;
using Microsoft.EntityFrameworkCore;

namespace Law.Infrastructure.Persistence;

public sealed class ChatStore(AppDbContext context) : IChatStore
{
    public async Task<ChatSummary> CreateAsync(
        string owner, string title, AgentVersion agent, DateTimeOffset now, DateTimeOffset expires, CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        await context.Database.ExecuteSqlAsync($"""
            INSERT INTO "AgentVersions" ("Id", "Provider", "Model", "Tools")
            VALUES ({agent.Id}, {agent.Provider}, {agent.Model}, {agent.Tools})
            ON CONFLICT ("Id") DO NOTHING
            """, ct);

        // A separate statement also sees a concurrent version insert that won the conflict.
        var chats = await context.Database.SqlQuery<ChatSummary>($"""
            INSERT INTO "Chats" ("Id", "Owner", "Title", "AgentId", "CreatedAt", "ExpiresAt", "TurnCount")
            SELECT {Guid.NewGuid()}, {owner}, {title}, "Id", {now}, {expires}, 0
            FROM "AgentVersions"
            WHERE "Id" = {agent.Id} AND "Provider" = {agent.Provider}
              AND "Model" = {agent.Model} AND "Tools" = {agent.Tools}
            RETURNING "Id", "Title", "AgentId", "CreatedAt", "ExpiresAt", "TurnCount"
            """).ToArrayAsync(ct);

        if (chats.Length == 0)
            throw new InvalidOperationException("Agent version already exists with different settings.");

        await transaction.CommitAsync(ct);
        return chats[0];
    }

    public async Task<IReadOnlyList<ChatSummary>> ListAsync(
        string owner, DateTimeOffset now, int offset, int limit, CancellationToken ct) =>
        await context.Database.SqlQuery<ChatSummary>($"""
            SELECT "Id", "Title", "AgentId", "CreatedAt", "ExpiresAt", "TurnCount"
            FROM "Chats"
            WHERE "Owner" = {owner} AND "ExpiresAt" > {now}
            ORDER BY "CreatedAt" DESC, "Id"
            LIMIT {limit} OFFSET {offset}
            """).ToArrayAsync(ct);

    public Task<ChatSummary?> GetAsync(string owner, Guid id, DateTimeOffset now, CancellationToken ct) =>
        context.Database.SqlQuery<ChatSummary>($"""
            SELECT "Id", "Title", "AgentId", "CreatedAt", "ExpiresAt", "TurnCount"
            FROM "Chats"
            WHERE "Owner" = {owner} AND "Id" = {id} AND "ExpiresAt" > {now}
            """).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<ChatContextTurn>> ContextAsync(
        string owner, Guid id, DateTimeOffset now, int throughNumber, int limit, CancellationToken ct) =>
        await context.Database.SqlQuery<ChatContextTurn>($"""
            SELECT t."Question", t."Answer"
            FROM "ChatTurns" AS t
            JOIN "Chats" AS c ON c."Id" = t."ChatId"
            WHERE c."Owner" = {owner} AND c."Id" = {id} AND c."ExpiresAt" > {now}
              AND t."Number" <= {throughNumber}
            ORDER BY t."Number" DESC LIMIT {limit}
            """).ToArrayAsync(ct);

    private sealed record TurnRow(int Number, string Question, string Answer, DateTimeOffset CreatedAt,
        string? ResponseJson);

    public async Task<IReadOnlyList<ChatTurn>> TurnsAsync(
        string owner, Guid id, DateTimeOffset now, int offset, int limit, CancellationToken ct)
    {
        var rows = await context.Database.SqlQuery<TurnRow>($"""
            SELECT t."Number", t."Question", t."Answer", t."CreatedAt", t."Response"::text AS "ResponseJson"
            FROM "ChatTurns" AS t
            JOIN "Chats" AS c ON c."Id" = t."ChatId"
            WHERE c."Owner" = {owner} AND c."Id" = {id} AND c."ExpiresAt" > {now}
            ORDER BY t."Number"
            LIMIT {limit} OFFSET {offset}
            """).ToArrayAsync(ct);
        return rows.Select(row => new ChatTurn(row.Number, row.Question, row.Answer, row.CreatedAt)
        {
            Response = row.ResponseJson is null ? null : JsonSerializer.Deserialize<JsonElement>(row.ResponseJson)
        }).ToArray();
    }

    public Task<bool> AppendAsync(
        string owner, Guid id, int expectedCount, string question, string answer, DateTimeOffset now, CancellationToken ct) =>
        AppendAsync(owner, id, expectedCount, question, answer, null, now, ct);

    public async Task<bool> AppendAsync(string owner, Guid id, int expectedCount, string question, string answer,
        string? responseJson, DateTimeOffset now, CancellationToken ct) =>
        await context.Database.ExecuteSqlAsync($"""
            WITH updated AS (
                UPDATE "Chats"
                SET "TurnCount" = "TurnCount" + 1
                WHERE "Owner" = {owner} AND "Id" = {id} AND "ExpiresAt" > {now}
                  AND "TurnCount" = {expectedCount}
                RETURNING "Id", "TurnCount"
            )
            INSERT INTO "ChatTurns" ("ChatId", "Number", "Question", "Answer", "CreatedAt", "Response")
            SELECT "Id", "TurnCount", {question}, {answer}, {now}, CAST({responseJson} AS jsonb) FROM updated
            """, ct) == 1;

    public async Task<bool> DeleteAsync(string owner, Guid id, DateTimeOffset now, CancellationToken ct) =>
        await context.Database.ExecuteSqlAsync($"""
            DELETE FROM "Chats"
            WHERE "Owner" = {owner} AND "Id" = {id} AND "ExpiresAt" > {now}
            """, ct) == 1;

    public Task<int> PurgeAsync(DateTimeOffset now, CancellationToken ct) =>
        context.Database.ExecuteSqlAsync($"""
            DELETE FROM "Chats" WHERE "Id" IN (
                SELECT "Id" FROM "Chats"
                WHERE "ExpiresAt" <= {now}
                ORDER BY "ExpiresAt", "Id"
                LIMIT 500 FOR UPDATE SKIP LOCKED
            )
            """, ct);
}
