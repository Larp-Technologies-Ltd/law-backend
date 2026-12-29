using Law.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace Law.Api.IntegrationTests;

public sealed class MigrationTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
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
