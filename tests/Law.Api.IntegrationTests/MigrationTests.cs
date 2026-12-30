using System.Net.Http.Json;
using Law.Application.Library;
using Law.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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
        await fixture.ResetDatabaseAsync();
    }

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
