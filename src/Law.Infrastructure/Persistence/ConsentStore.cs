using System.Data;
using Law.Application.Bridge;
using Microsoft.EntityFrameworkCore;

namespace Law.Infrastructure.Persistence;

public sealed class ConsentStore(AppDbContext context, TimeProvider clock) : IConsentStore
{
    private const int Limit = 1000;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private sealed record Row(Guid Id, string Action, string Description, string Type, string? Origin,
        string Agent, long ExpiresAtTicks, string? Decision, bool Consumed)
    {
        public ConsentRequest ToRequest() =>
            new(Id, Action, Description, Type, Origin, Agent, new DateTimeOffset(ExpiresAtTicks, TimeSpan.Zero));
    }

    public Task<(ConsentResult Result, ConsentRequest? Request)> CreateAsync(string owner, string agent,
        string action, string description, string type, string? origin, CancellationToken ct) =>
        LockedAsync<(ConsentResult, ConsentRequest?)>(async (now, _) =>
        {
            var count = await context.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM "AgentConsents"
                """).SingleAsync(ct);
            if (count >= Limit) return (ConsentResult.Full, null);

            var request = new ConsentRequest(Guid.NewGuid(), action, description, type, origin, agent, now + Lifetime);
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO "AgentConsents"
                    ("Id", "Owner", "Agent", "Action", "Description", "Type", "Origin", "ExpiresAtTicks")
                VALUES ({request.Id}, {owner}, {agent}, {action}, {description}, {type}, {origin},
                        {request.ExpiresAt.UtcTicks})
                """, ct);
            return (ConsentResult.Success, request);
        }, ct);

    public async Task<IReadOnlyList<ConsentRequest>> PendingAsync(string owner, CancellationToken ct)
    {
        // Polling is read-only. Filter by expiry even if the cleanup worker is unavailable.
        var rows = await context.Database.SqlQuery<Row>($"""
            SELECT "Id", "Action", "Description", "Type", "Origin", "Agent", "ExpiresAtTicks", "Decision", "Consumed"
            FROM "AgentConsents" WHERE "Owner" = {owner} AND "Decision" IS NULL
              AND "ExpiresAtTicks" > {clock.GetUtcNow().UtcTicks}
            ORDER BY "ExpiresAtTicks", "Id"
            """).ToArrayAsync(ct);
        return rows.Select(row => row.ToRequest()).ToArray();
    }

    public Task<ConsentResult> DecideAsync(string owner, Guid id, string decision, CancellationToken ct) =>
        LockedAsync(async (_, _) =>
        {
            var changed = await context.Database.ExecuteSqlAsync($"""
                UPDATE "AgentConsents" SET "Decision" = {decision}
                WHERE "Id" = {id} AND "Owner" = {owner} AND "Decision" IS NULL
                """, ct);
            if (changed == 1) return ConsentResult.Success;
            var owned = await context.Database.SqlQuery<bool>($"""
                SELECT EXISTS (SELECT FROM "AgentConsents" WHERE "Id" = {id} AND "Owner" = {owner}) AS "Value"
                """).SingleAsync(ct);
            return owned ? ConsentResult.Conflict : ConsentResult.NotFound;
        }, ct);

    public Task<(ConsentResult Result, ConsentReceipt? Receipt)> ConsumeAsync(string agent, Guid id, CancellationToken ct) =>
        LockedAsync<(ConsentResult, ConsentReceipt?)>(async (_, _) =>
        {
            var row = await context.Database.SqlQuery<Row>($"""
                SELECT "Id", "Action", "Description", "Type", "Origin", "Agent", "ExpiresAtTicks", "Decision", "Consumed"
                FROM "AgentConsents" WHERE "Id" = {id} AND "Agent" = {agent}
                """).SingleOrDefaultAsync(ct);
            if (row is null) return (ConsentResult.NotFound, null);
            if (row.Decision is null || row.Consumed) return (ConsentResult.Conflict, null);
            await context.Database.ExecuteSqlAsync($"""
                UPDATE "AgentConsents" SET "Consumed" = TRUE WHERE "Id" = {id}
                """, ct);
            return (ConsentResult.Success, new ConsentReceipt(row.Decision, row.ToRequest()));
        }, ct);

    public Task<int> PurgeExpiredAsync(CancellationToken ct) =>
        LockedAsync((_, deleted) => Task.FromResult(deleted), ct);

    private async Task<T> LockedAsync<T>(Func<DateTimeOffset, int, Task<T>> operation, CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        // Take the lock in a separate statement so subsequent snapshots see the previous holder's commit.
        await context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(20270101000300)", ct);
        var now = clock.GetUtcNow();
        var deleted = await context.Database.ExecuteSqlAsync($"""
            DELETE FROM "AgentConsents" WHERE "ExpiresAtTicks" <= {now.UtcTicks}
            """, ct);
        var result = await operation(now, deleted);
        await transaction.CommitAsync(ct);
        return result;
    }
}
