using System.Net.Http.Json;
using Law.Application.Library;
using Law.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Law.Api.IntegrationTests;

public sealed class MigrationTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Fact]
    public async Task GlossaryMigration_PreservesLegacyRowsAndProtectsScopedData()
    {
        await fixture.ResetDatabaseAsync();
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var migrator = db.GetService<IMigrator>();
        const string previous = "20261229220000_AddSlavicSearchVector";
        await migrator.MigrateAsync(previous);
        var id = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "GlossaryTerms" ("Id", "Term", "Definition", "CreatedAtUtc")
            VALUES ({id}, 'Act', 'Original', {DateTimeOffset.UtcNow})
            """);
        await migrator.MigrateAsync();

        var term = await db.GlossaryTerms.AsNoTracking().SingleAsync(t => t.Id == id);
        Assert.Null(term.CountryId);
        Assert.Null(term.Language);
        Assert.Equal("Original", term.Definition);
        var page = await fixture.Client.GetFromJsonAsync<PagedResponse<GlossaryTermDto>>(
            "/api/glossary?country=UA&language=uk");
        Assert.NotNull(page);
        Assert.Equal(0, page.Total);
        Assert.Empty(page.Items);
        using var response = await fixture.Client.GetAsync($"/api/glossary/{id}?country=UA&language=uk");
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);

        var countryId = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Countries" ("Id", "Name", "Code", "CreatedAtUtc")
            VALUES ({countryId}, 'Ukraine', 'UA', {DateTimeOffset.UtcNow});
            UPDATE "GlossaryTerms" SET "CountryId" = {countryId}, "Language" = 'uk' WHERE "Id" = {id};
            """);
        var duplicate = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync($"""
            INSERT INTO "GlossaryTerms" ("Id", "Term", "Definition", "CountryId", "Language", "CreatedAtUtc")
            VALUES ({Guid.NewGuid()}, 'Act', 'Duplicate', {countryId}, 'uk', {DateTimeOffset.UtcNow})
            """));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, duplicate.SqlState);

        var rollback = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(previous));
        Assert.Contains("Rollback would lose glossary", rollback.MessageText);
        Assert.True(await db.GlossaryTerms.AnyAsync(t => t.Id == id && t.CountryId == countryId && t.Language == "uk"));
        await ResetCurrentSchemaAsync();
    }

    [Fact]
    public async Task AgentBridgeMigration_PreservesLibraryAndProtectsExistingBriefs()
    {
        await fixture.ResetDatabaseAsync();
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var migrator = db.GetService<IMigrator>();
        const string previous = "20261230222758_AddLocalizedArticles";
        await migrator.MigrateAsync(previous);
        using var factory = CreateDownlevelFactory(db);
        // The old schema stays isolated: startup and OpenAPI must not require the new table.
        using var openApi = await factory.CreateClient().GetAsync("/openapi/v1.json");
        Assert.Equal(System.Net.HttpStatusCode.OK, openApi.StatusCode);

        var countryId = Guid.NewGuid();
        var documentId = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow;
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Countries" ("Id", "Name", "Code", "CreatedAtUtc")
            VALUES ({countryId}, 'Ukraine', 'UA', {createdAt});
            INSERT INTO "Topics" ("Id", "Name", "CreatedAtUtc")
            VALUES ({Guid.NewGuid()}, 'Information law', {createdAt});
            INSERT INTO "LegalDocuments" ("Id", "Title", "Content", "Type", "CountryId", "TopicId", "CreatedAtUtc")
            SELECT {documentId}, 'Existing law', 'Original text', 'law', {countryId}, "Id", {createdAt} FROM "Topics"
            """);
        await migrator.MigrateAsync();
        var document = await db.LegalDocuments.AsNoTracking().SingleAsync(d => d.Id == documentId);
        Assert.Equal("Existing law", document.Title.Value);
        Assert.Equal(countryId, document.CountryId);

        var brief = new Law.Application.Bridge.Brief(Guid.NewGuid(), Guid.NewGuid(), "site", "orchestrator",
            "Synthetic question", createdAt, createdAt.AddDays(1));
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "AgentBriefs" ("Id", "ThreadId", "Sender", "Recipient", "Summary", "CreatedAt", "ExpiresAt")
            VALUES ({brief.Id}, {brief.ThreadId}, {brief.Sender}, {brief.Recipient},
                    {brief.Summary}, {brief.CreatedAt}, {brief.ExpiresAt})
            """);
        var rollback = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(previous));
        Assert.Contains("Rollback would discard agent briefs", rollback.MessageText);
        Assert.Equal(1L, await db.Database.SqlQueryRaw<long>("SELECT count(*) AS \"Value\" FROM \"AgentBriefs\"").SingleAsync());
        await db.Database.ExecuteSqlAsync($"DELETE FROM \"AgentBriefs\" WHERE \"Id\" = {brief.Id}");
        await migrator.MigrateAsync(previous);
        using (var downlevel = CreateDownlevelFactory(db))
        {
            using var response = await downlevel.CreateClient().GetAsync("/openapi/v1.json");
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        }
        var restored = await db.LegalDocuments.AsNoTracking().SingleAsync(d => d.Id == documentId);
        Assert.Equal(documentId, restored.Id);
        Assert.Equal("Existing law", restored.Title.Value);
        await migrator.MigrateAsync();
        // Reapplying the migration must not duplicate or repopulate retained library data.
        var repeated = await db.LegalDocuments.AsNoTracking().SingleAsync(d => d.Id == documentId);
        Assert.Equal(document.Id, repeated.Id);
        Assert.Equal("Existing law", repeated.Title.Value);
        await ResetCurrentSchemaAsync();
    }

    [Fact]
    public async Task ChatSnapshots_PreserveLegacyRowsAndBlockLossyRollback()
    {
        await fixture.ResetDatabaseAsync();
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var migrator = db.GetService<IMigrator>();
        const string previous = "20270101000100_AgentBridge";
        await migrator.MigrateAsync(previous);
        var id = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "AgentVersions" VALUES ('old','stub','stub','documents');
            INSERT INTO "Chats" VALUES ({id},'owner','Legacy','old',now(),now()+interval '1 day',1);
            INSERT INTO "ChatTurns" VALUES ({id},1,'Q','A',now());
            """);
        await migrator.MigrateAsync();
        var store = new Law.Infrastructure.Persistence.ChatStore(db);
        var legacy = Assert.Single(await store.TurnsAsync("owner", id, DateTimeOffset.UtcNow, 0, 2, default));
        Assert.Null(legacy.Response);
        Assert.Equal("A", legacy.Answer);
        await migrator.MigrateAsync(previous);
        await migrator.MigrateAsync();
        await Assert.ThrowsAsync<PostgresException>(() =>
            store.AppendAsync("owner", id, 1, "Q", "A", "[]", DateTimeOffset.UtcNow, default));
        Assert.True(await store.AppendAsync("owner", id, 1, "Q", "A", "{}", DateTimeOffset.UtcNow, default));
        var error = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(previous));
        Assert.Contains("Rollback would discard chat response snapshots", error.MessageText);
        Assert.True(await store.DeleteAsync("owner", id, DateTimeOffset.UtcNow, default));
        await db.Database.ExecuteSqlRawAsync("""DELETE FROM "AgentVersions" WHERE "Id" = 'old'""");
        await fixture.ResetDatabaseAsync();
    }

    private async Task ResetCurrentSchemaAsync()
    {
        await fixture.ResetDatabaseAsync();
    }

    private WebApplicationFactory<Program> CreateDownlevelFactory(AppDbContext db) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:DefaultConnection", db.Database.GetConnectionString()!)
            .UseSetting("Database:AutoMigrate", "false"));

    [Fact]
    public async Task ExistingSource_IsBackfilledFromName()
    {
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261229152108_InitialCreate");
        var id = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "LawSources" ("Id", "Name", "Url", "Type", "CreatedAtUtc")
            VALUES ({id}, {"Existing source"}, {"https://example.com"}, {"official"}, {DateTimeOffset.UtcNow})
            """);
        var countryId = Guid.NewGuid();
        var topicId = Guid.NewGuid();
        var documentId = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Countries" ("Id", "Name", "Code", "CreatedAtUtc")
            VALUES ({countryId}, {"Ukraine"}, {"UA"}, {DateTimeOffset.UtcNow});
            INSERT INTO "Topics" ("Id", "Name", "CreatedAtUtc")
            VALUES ({topicId}, {"Migration test"}, {DateTimeOffset.UtcNow});
            INSERT INTO "LegalDocuments" ("Id", "Title", "Content", "Type", "CountryId", "TopicId", "CreatedAtUtc")
            VALUES ({documentId}, {"Prior document"}, {"Державною мовою"}, {"law"}, {countryId}, {topicId}, {DateTimeOffset.UtcNow});
            """);

        await migrator.MigrateAsync();

        var source = await db.LawSources.AsNoTracking().SingleAsync(source => source.Id == id);
        Assert.Equal("Existing source", source.Title);
        Assert.Null(source.Publisher);
        var fragments = await db.Database.SqlQuery<int>($"""
            SELECT count(*)::integer AS "Value" FROM "DocumentSearchFragments"
            WHERE "DocumentId" = {documentId} AND "SearchVectorSlavic" @@ to_tsquery('russian', 'державна')
            """).SingleAsync();
        Assert.Equal(1, fragments);
    }
}
