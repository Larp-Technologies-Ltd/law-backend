using Law.Application.Bridge;
using Law.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Law.Api.IntegrationTests;

public sealed class ConsentStoreTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Fact]
    public async Task LastSlotIsShared_ConsumedRowsExpire_AndRollbackRequiresEmptyTable()
    {
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var clock = new Clock();
        var store = new ConsentStore(db, clock);
        var expires = clock.Now.AddMinutes(5);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "AgentConsents"
              ("Id", "Owner", "Agent", "Action", "Description", "Type", "ExpiresAtTicks", "Decision", "Consumed")
            SELECT gen_random_uuid(), 'owner', 'site', 'save', 'draft', 'data_write', {expires.UtcTicks}, 'approved', true
            FROM generate_series(1, 999)
            """);
        async Task<ConsentResult> Create()
        {
            using var replica = fixture.Services.CreateScope();
            var writer = new ConsentStore(replica.ServiceProvider.GetRequiredService<AppDbContext>(), clock);
            return (await writer.CreateAsync("owner", "site", "save", "draft", "data_write", null, default)).Result;
        }
        var results = await Task.WhenAll(Create(), Create());
        Assert.Single(results, result => result == ConsentResult.Success);
        Assert.Single(results, result => result == ConsentResult.Full);
        var migrator = db.GetService<IMigrator>();
        const string previous = "20270101000200_ChatTurnResponses";
        var error = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(previous));
        Assert.Contains("Rollback would discard agent consents", error.MessageText);
        clock.Now = expires.AddTicks(-1);
        Assert.Equal(0, await store.PurgeExpiredAsync(default));
        Assert.Single(await store.PendingAsync("owner", default));
        clock.Now = expires;
        Assert.Empty(await store.PendingAsync("owner", default));
        Assert.Equal(1000, await store.PurgeExpiredAsync(default));
        Assert.Equal(0, await store.PurgeExpiredAsync(default));
        await migrator.MigrateAsync(previous);
        await migrator.MigrateAsync();
        Assert.Equal(ConsentResult.Success, await Create());
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
