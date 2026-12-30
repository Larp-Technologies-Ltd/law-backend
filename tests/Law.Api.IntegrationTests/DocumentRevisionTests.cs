using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Law.Application.AIGateway;
using Law.Application.Library;
using Law.Domain.Entities;
using Law.Infrastructure.AI;
using Law.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Law.Api.IntegrationTests;

[CollectionDefinition(nameof(DocumentRevisionTests), DisableParallelization = true)]
public sealed class DocumentRevisionCollection;

[Collection(nameof(DocumentRevisionTests))]
public sealed class DocumentRevisionTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    private const string PreviousMigration = "20261230195156_ScopeGlossaryByCountryAndLanguage";
    private const string RevisionMigration = "20261230213734_AddDocumentRevisions";

    [Fact]
    public async Task Migration_PreservesLegacyDocumentAndAppliesDefaultsToOldShapeInserts()
    {
        await fixture.ResetDatabaseAsync();
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var migrator = db.GetService<IMigrator>();
        var documentId = Guid.NewGuid();
        var newDocumentId = Guid.NewGuid();
        var countryId = Guid.NewGuid();
        var topicId = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow;
        const string title = "Prior document";
        const string content = "Исходный текст";

        try
        {
            await migrator.MigrateAsync(PreviousMigration);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "Countries" ("Id", "Name", "Code", "CreatedAtUtc")
                VALUES ({countryId}, 'Germany', 'DE', {createdAt});
                INSERT INTO "Topics" ("Id", "Name", "CreatedAtUtc")
                VALUES ({topicId}, 'Legacy law', {createdAt});
                """);
            await InsertLegacyDocumentAsync(documentId);

            await migrator.MigrateAsync();
            await InsertLegacyDocumentAsync(newDocumentId);

            var defaultedRows = await db.Database.SqlQuery<int>($"""
                SELECT count(*)::integer AS "Value" FROM "LegalDocuments"
                WHERE "Id" IN ({documentId}, {newDocumentId})
                  AND "ActId" IS NULL AND "Version" = 1 AND "IsSelected"
                  AND "ContentSha256" IS NULL AND "PublicationUrl" IS NULL AND "PublishedAt" IS NULL
                """).SingleAsync();
            Assert.Equal(2, defaultedRows);

            var detail = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/documents/{documentId}");
            Assert.Equal(documentId, detail.GetProperty("id").GetGuid());
            Assert.Equal(documentId, detail.GetProperty("actId").GetGuid());
            Assert.Equal(1, detail.GetProperty("version").GetInt32());
            Assert.True(detail.GetProperty("isSelected").GetBoolean());
            Assert.Equal(JsonValueKind.Null, detail.GetProperty("contentSha256").ValueKind);
            Assert.Equal(JsonValueKind.Null, detail.GetProperty("publicationUrl").ValueKind);
            Assert.Equal(JsonValueKind.Null, detail.GetProperty("publishedAt").ValueKind);
            Assert.Equal(title, detail.GetProperty("title").GetString());
            Assert.Equal(content, detail.GetProperty("content").GetString());

            var page = await fixture.Client.GetFromJsonAsync<PagedResponse<DocumentListItemDto>>("/api/documents");
            Assert.NotNull(page);
            Assert.Equal(2, page.Total);
            Assert.Contains(page.Items, item => item.Id == documentId);
            Assert.Contains(page.Items, item => item.Id == newDocumentId);

            await migrator.MigrateAsync(PreviousMigration);
            Assert.Equal(PreviousMigration, (await db.Database.GetAppliedMigrationsAsync()).Last());
            var rolledBackContent = await db.Database.SqlQuery<string>($"""
                SELECT "Content" AS "Value" FROM "LegalDocuments" WHERE "Id" = {documentId}
                """).SingleAsync();
            Assert.Equal(content, rolledBackContent);
        }
        finally
        {
            await migrator.MigrateAsync();
            await fixture.ResetDatabaseAsync();
        }

        Task<int> InsertLegacyDocumentAsync(Guid id) => db.Database.ExecuteSqlAsync($"""
            INSERT INTO "LegalDocuments" ("Id", "Title", "Content", "Type", "CountryId", "TopicId", "CreatedAtUtc")
            VALUES ({id}, {title}, {content}, 'law', {countryId}, {topicId}, {createdAt});
            """);
    }

    [Fact]
    public async Task Migration_BlocksRollbackEvenForSelectedFirstRevision()
    {
        await fixture.ResetDatabaseAsync();
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var migrator = db.GetService<IMigrator>();
        var document = LegalDocument.Create("Versioned document", Country.Create("Germany", "DE"),
            Topic.Create("Civil law"), "law", content: "Versioned text");
        var actId = Guid.NewGuid();
        const string url = "https://example.com/revision/1";
        var publishedAt = new DateOnly(2020, 1, 2);

        try
        {
            await SeedDocumentsAsync(document);
            await SetRevisionAsync(db, document.Id, actId, 1, url, publishedAt, isSelected: true);

            await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(PreviousMigration));

            Assert.Equal(RevisionMigration, (await db.Database.GetAppliedMigrationsAsync()).Last());
            var detail = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/documents/{document.Id}");
            AssertRevision(detail, document, actId, 1, url, publishedAt, isSelected: true);
        }
        finally
        {
            await migrator.MigrateAsync();
            await fixture.ResetDatabaseAsync();
        }
    }

    [Fact]
    public async Task ArchivedRevisions_AreAvailableByIdButExcludedFromListsCatalogsAndAi()
    {
        await fixture.ResetDatabaseAsync();
        var country = Country.Create("Germany", "DE");
        var topic = Topic.Create("Civil law");
        var archivedCountry = Country.Create("Switzerland", "CH");
        var archivedTopic = Topic.Create("Archived law");
        const string historicalTerm = "archivemarkwort";
        const string sharedTerm = "geltungsmarkwort";
        var archived = LegalDocument.Create("Civil act, original", country, topic, "law",
            content: $"{historicalTerm} {sharedTerm}.\r\nСтаття 1.");
        archived.AddLawSource(LawSource.Create("Original source", "https://example.com/civil/source", "official"));
        var selected = LegalDocument.Create("Civil act, revised", country, topic, "law",
            content: $"{sharedTerm}. Стаття 2.");
        var archivedOnly = LegalDocument.Create("Archived act", archivedCountry, archivedTopic, "law",
            content: "No selected version.");
        var actId = Guid.NewGuid();
        const string archivedUrl = "https://example.com/civil/1";
        const string selectedUrl = "https://example.com/civil/2";
        var archivedDate = new DateOnly(2020, 2, 29);

        await SeedDocumentsAsync(archived, selected, archivedOnly);
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await SetRevisionAsync(db, archived.Id, actId, 1, archivedUrl, archivedDate, isSelected: true);
        await SetRevisionAsync(db, selected.Id, actId, 2, selectedUrl, publishedAt: null, isSelected: false);
        await SetRevisionAsync(db, archivedOnly.Id, Guid.NewGuid(), 1, "https://example.com/archived/1",
            archivedDate, isSelected: false);

        Assert.IsType<StubAIGateway>(scope.ServiceProvider.GetRequiredService<IAIGateway>());
        using var originalResponse = await AskAsync(historicalTerm);
        Assert.Equal(HttpStatusCode.OK, originalResponse.StatusCode);
        var originalAnswer = await originalResponse.Content.ReadFromJsonAsync<JsonElement>();
        var originalSource = Assert.Single(originalAnswer.GetProperty("sources").EnumerateArray());
        var originalId = originalSource.GetProperty("documentId").GetGuid();
        Assert.Equal(archived.Id, originalId);

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await db.Database.ExecuteSqlAsync($"""
                UPDATE "LegalDocuments" SET "IsSelected" = false WHERE "Id" = {archived.Id};
                UPDATE "LegalDocuments" SET "IsSelected" = true WHERE "Id" = {selected.Id};
                """);
            await transaction.CommitAsync();
        }

        var archivedDetail = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/documents/{originalId}");
        AssertRevision(archivedDetail, archived, actId, 1, archivedUrl, archivedDate, isSelected: false);
        var originalRange = originalSource.GetProperty("textRange");
        var originalContent = archivedDetail.GetProperty("content").GetString()!;
        Assert.Equal(originalSource.GetProperty("excerpt").GetString(), originalContent.Substring(
            originalRange.GetProperty("start").GetInt32(), originalRange.GetProperty("length").GetInt32()));
        var archivedSource = Assert.Single(archivedDetail.GetProperty("lawSources").EnumerateArray());
        Assert.Equal("https://example.com/civil/source", archivedSource.GetProperty("url").GetString());
        AssertRevision(await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/documents/{selected.Id}"),
            selected, actId, 2, selectedUrl, publishedAt: null, isSelected: true);
        using var missing = await fixture.Client.GetAsync($"/api/documents/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var page = await fixture.Client.GetFromJsonAsync<PagedResponse<DocumentListItemDto>>(
            "/api/documents?pageSize=1");
        Assert.NotNull(page);
        Assert.Equal(1, page.Total);
        Assert.Equal(selected.Id, Assert.Single(page.Items).Id);
        var nextPage = await fixture.Client.GetFromJsonAsync<PagedResponse<DocumentListItemDto>>(
            "/api/documents?page=2&pageSize=1");
        Assert.NotNull(nextPage);
        Assert.Equal(1, nextPage.Total);
        Assert.Empty(nextPage.Items);
        var archivedPage = await fixture.Client.GetFromJsonAsync<PagedResponse<DocumentListItemDto>>(
            $"/api/documents?country=CH&topic={archivedTopic.Id}");
        Assert.NotNull(archivedPage);
        Assert.Equal(0, archivedPage.Total);
        Assert.Empty(archivedPage.Items);

        var catalogCountry = Assert.Single((await fixture.Client.GetFromJsonAsync<CountryDto[]>("/api/countries"))!);
        Assert.Equal(country.Id, catalogCountry.Id);
        var catalogTopic = Assert.Single((await fixture.Client.GetFromJsonAsync<TopicDto[]>("/api/topics"))!);
        Assert.Equal(topic.Id, catalogTopic.Id);
        Assert.Empty((await fixture.Client.GetFromJsonAsync<TopicDto[]>("/api/topics?country=CH"))!);

        using var noMatch = await AskAsync(historicalTerm);
        Assert.Equal(HttpStatusCode.NotFound, noMatch.StatusCode);
        using var match = await AskAsync(sharedTerm);
        Assert.Equal(HttpStatusCode.OK, match.StatusCode);
        var answer = await match.Content.ReadFromJsonAsync<JsonElement>();
        var source = Assert.Single(answer.GetProperty("sources").EnumerateArray());
        Assert.Equal(selected.Id, source.GetProperty("documentId").GetGuid());
        Assert.Contains(sharedTerm, source.GetProperty("excerpt").GetString());

        Task<HttpResponseMessage> AskAsync(string term) => fixture.Client.PostAsJsonAsync("/api/ai/ask", new
        {
            messages = new[] { new { role = "user", content = term } },
            country = country.Code.Value,
            topic = topic.Id,
            model = "stub"
        });
    }

    private Task SeedDocumentsAsync(params LegalDocument[] documents) => fixture.SeedAsync(db =>
    {
        db.AddRange(documents);
        return Task.CompletedTask;
    });

    private static async Task SetRevisionAsync(AppDbContext db, Guid id, Guid actId, int version, string url,
        DateOnly? publishedAt, bool isSelected)
    {
        var affectedRows = await db.Database.ExecuteSqlAsync($"""
            UPDATE "LegalDocuments"
            SET "ActId" = {actId}, "Version" = {version}, "PublicationUrl" = {url},
                "PublishedAt" = CAST({publishedAt} AS date),
                "ContentSha256" = encode(sha256(convert_to("Content", 'UTF8')), 'hex'), "IsSelected" = {isSelected}
            WHERE "Id" = {id}
            """);
        Assert.Equal(1, affectedRows);
    }

    private static void AssertRevision(JsonElement detail, LegalDocument document, Guid actId, int version,
        string url, DateOnly? publishedAt, bool isSelected)
    {
        Assert.Equal(document.Id, detail.GetProperty("id").GetGuid());
        Assert.Equal(document.Title.Value, detail.GetProperty("title").GetString());
        Assert.Equal(document.Content, detail.GetProperty("content").GetString());
        Assert.Equal(actId, detail.GetProperty("actId").GetGuid());
        Assert.Equal(version, detail.GetProperty("version").GetInt32());
        Assert.Equal(isSelected, detail.GetProperty("isSelected").GetBoolean());
        Assert.Equal(url, detail.GetProperty("publicationUrl").GetString());
        Assert.Equal(publishedAt, detail.GetProperty("publishedAt").Deserialize<DateOnly?>());
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(document.Content!))),
            detail.GetProperty("contentSha256").GetString());
    }
}
