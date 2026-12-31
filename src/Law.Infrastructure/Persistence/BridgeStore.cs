using Law.Application.Bridge;
using Microsoft.EntityFrameworkCore;

namespace Law.Infrastructure.Persistence;

public sealed class BridgeStore(AppDbContext context) : IBridgeStore
{
    public async Task<Brief?> SendAsync(Brief message, CancellationToken ct)
    {
        var inserted = await context.Database.SqlQuery<Brief>($"""
            INSERT INTO "AgentBriefs" ("Id", "ThreadId", "Sender", "Recipient", "Summary", "CreatedAt", "ExpiresAt")
            VALUES ({message.Id}, {message.ThreadId}, {message.Sender}, {message.Recipient},
                    {message.Summary}, {message.CreatedAt}, {message.ExpiresAt})
            ON CONFLICT ("Id") DO NOTHING
            RETURNING "Id", "ThreadId", "Sender", "Recipient", "Summary", "CreatedAt", "ExpiresAt"
            """).ToArrayAsync(ct);

        // A conflict is a duplicate delivery, not permission to discard another agent's error.
        return inserted.SingleOrDefault();
    }

    public async Task<IReadOnlyList<Brief>> InboxAsync(string recipient, DateTimeOffset now, CancellationToken ct) =>
        await context.Database.SqlQuery<Brief>($"""
            SELECT "Id", "ThreadId", "Sender", "Recipient", "Summary", "CreatedAt", "ExpiresAt"
            FROM "AgentBriefs"
            WHERE "Recipient" = {recipient} AND "ExpiresAt" > {now}
            ORDER BY "CreatedAt", "Id"
            LIMIT 50
            """).ToArrayAsync(ct);

    public Task<Brief?> FindAsync(string recipient, Guid id, DateTimeOffset now, CancellationToken ct) =>
        context.Database.SqlQuery<Brief>($"""
            SELECT "Id", "ThreadId", "Sender", "Recipient", "Summary", "CreatedAt", "ExpiresAt"
            FROM "AgentBriefs"
            WHERE "Recipient" = {recipient} AND "Id" = {id} AND "ExpiresAt" > {now}
            """).SingleOrDefaultAsync(ct);

    public async Task<bool> AckAsync(string recipient, Guid id, DateTimeOffset now, CancellationToken ct) =>
        await context.Database.ExecuteSqlAsync($"""
            DELETE FROM "AgentBriefs"
            WHERE "Recipient" = {recipient} AND "Id" = {id} AND "ExpiresAt" > {now}
            """, ct) == 1;

    public Task<int> PurgeAsync(DateTimeOffset now, CancellationToken ct) =>
        context.Database.ExecuteSqlAsync($"""
            DELETE FROM "AgentBriefs" WHERE "Id" IN (
                SELECT "Id" FROM "AgentBriefs"
                WHERE "ExpiresAt" <= {now}
                ORDER BY "ExpiresAt", "Id"
                LIMIT 500 FOR UPDATE SKIP LOCKED
            )
            """, ct);
}
