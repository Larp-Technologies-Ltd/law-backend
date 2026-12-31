using Law.Domain.Entities;
using Law.Application.Library;
using Law.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Law.Api.IntegrationTests;

public sealed class SearchFragmentTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Theory]
    [InlineData(VerifiedPublication.AppealsLawUrl, VerifiedPublication.AppealsLawSha256)]
    [InlineData(VerifiedPublication.PersonalDataLawUrl, VerifiedPublication.PersonalDataLawSha256)]
    public async Task Search_UsesExactVerifiedPublicationPairForTieBreaking(string url, string hash)
    {
        await fixture.ResetDatabaseAsync();
        var country = Country.Create("Ukraine", "UA");
        var topic = Topic.Create("Law");
        var verified = LegalDocument.Create("Verified", country, topic, "Law", content: "distinctiveword");
        var ordinary = LegalDocument.Create("Ordinary", country, topic, "Law", content: "distinctiveword");
        var wrongHash = LegalDocument.Create("Wrong hash", country, topic, "Law", content: "distinctiveword");
        await fixture.SeedAsync(db =>
        {
            db.AddRange(verified, ordinary, wrongHash);
            db.Entry(verified).Property(d => d.CreatedAtUtc).CurrentValue = DateTimeOffset.UnixEpoch;
            db.Entry(ordinary).Property(d => d.CreatedAtUtc).CurrentValue = DateTimeOffset.UnixEpoch.AddDays(2);
            db.Entry(wrongHash).Property(d => d.CreatedAtUtc).CurrentValue = DateTimeOffset.UnixEpoch.AddDays(1);
            return Task.CompletedTask;
        });

        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Shadow the table on this connection only: synthetic text cannot have a pinned hash.
        await db.Database.OpenConnectionAsync();
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                """CREATE TEMP TABLE "LegalDocuments" AS SELECT * FROM public."LegalDocuments" """);
            await db.Database.ExecuteSqlAsync($"""
                UPDATE "LegalDocuments"
                SET "ActId" = "Id", "PublicationUrl" = {url}, "ContentSha256" = {hash}
                WHERE "Id" = {verified.Id}
                """);
            await db.Database.ExecuteSqlAsync($"""
                UPDATE "LegalDocuments"
                SET "ActId" = "Id", "PublicationUrl" = {url}, "ContentSha256" = {new string('0', 64)}
                WHERE "Id" = {wrongHash.Id}
                """);

            var reader = new DocumentReader(db);
            var sources = await reader.FindRelevantSourcesAsync(
                DocumentFilter.Create("UA", topic.Id), "distinctiveword", 5);

            Assert.Equal(new[] { verified.Id, ordinary.Id, wrongHash.Id },
                sources.Select(source => source.Document.Id).ToArray());
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    [Fact]
    public async Task Search_DoesNotLetCountryNameDominateQuestion()
    {
        await fixture.ResetDatabaseAsync();
        var country = Country.Create("Ukraine", "UA");
        var topic = Topic.Create("Law");
        var doc = LegalDocument.Create("Constitution", country, topic, "Law",
            content: "Державною мовою є українська. " + new string('x', 2000) +
                string.Concat(Enumerable.Repeat(" Держава України ", 100)));
        await fixture.SeedAsync(db => { db.Add(doc); return Task.CompletedTask; });
        using var scope = fixture.Services.CreateScope();
        var reader = new DocumentReader(scope.ServiceProvider.GetRequiredService<AppDbContext>());

        var result = await reader.FindRelevantSourcesAsync(
            DocumentFilter.Create("UA", null), "Якою є державна мова України?", 5);

        Assert.Contains("Державною мовою", Assert.Single(result).Excerpt);
    }

    [Fact]
    public async Task Search_FindsOlderRelevantDocumentAndLateExcerpt_WithoutFallback()
    {
        await fixture.ResetDatabaseAsync();
        var country = Country.Create("Ukraine", "UA");
        var otherCountry = Country.Create("United States", "US");
        var topic = Topic.Create("Law");
        var relevant = LegalDocument.Create("Relevant", country, topic, "Law",
            content: new string('x', 4000) + " election");
        var newer = Enumerable.Range(1, 7)
            .Select(index => LegalDocument.Create($"Other {index}", country, topic, "Law", content: "Taxes and customs"))
            .ToArray();
        var wrongCountry = LegalDocument.Create("Wrong country", otherCountry, topic, "Law", content: "election");
        await fixture.SeedAsync(db =>
        {
            db.Add(relevant);
            db.Entry(relevant).Property(item => item.CreatedAtUtc).CurrentValue = DateTimeOffset.UnixEpoch;
            db.AddRange(newer);
            db.Add(wrongCountry);
            return Task.CompletedTask;
        });

        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var reader = new DocumentReader(db);
        var sources = await reader.FindRelevantSourcesAsync(
            DocumentFilter.Create("UA", topic.Id), "What election?", 5);

        var selected = Assert.Single(sources);
        Assert.Equal(relevant.Id, selected.Document.Id);
        Assert.Contains("election", selected.Excerpt);
        Assert.Empty(await reader.FindRelevantSourcesAsync(DocumentFilter.Create("UA", topic.Id), "unmatchedword", 5));
        Assert.Empty(await reader.FindRelevantSourcesAsync(DocumentFilter.Create("UA", topic.Id), "what", 5));
    }

    [Fact]
    public async Task Fragments_AreBackfilledOnWrite_UpdatedAndDeleted()
    {
        await fixture.ResetDatabaseAsync();
        var document = LegalDocument.Create("Law", Country.Create("Ukraine", "UA"),
            Topic.Create("Law"), "Law", content: new string('x', 2000) + " distinctiveword");
        await fixture.SeedAsync(db =>
        {
            db.Add(document);
            return Task.CompletedTask;
        });
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var fragments = await db.Database.SqlQuery<string>($"""
            SELECT "Text" AS "Value" FROM "DocumentSearchFragments"
            WHERE "DocumentId" = {document.Id} ORDER BY "Ordinal"
            """).ToListAsync();
        Assert.Equal(2, fragments.Count);
        Assert.Contains("distinctiveword", fragments[1]);
        Assert.Equal(1800, fragments[0].Length);

        await db.Database.ExecuteSqlAsync($"""
            UPDATE "LegalDocuments" SET "Content" = {"New text"} WHERE "Id" = {document.Id}
            """);
        fragments = await db.Database.SqlQuery<string>($"""
            SELECT "Text" AS "Value" FROM "DocumentSearchFragments"
            WHERE "DocumentId" = {document.Id} ORDER BY "Ordinal"
            """).ToListAsync();
        Assert.Equal("New text", Assert.Single(fragments));

        await db.Database.ExecuteSqlAsync($"""DELETE FROM "LegalDocuments" WHERE "Id" = {document.Id}""");
        var count = await db.Database.SqlQuery<int>($"""
            SELECT count(*)::integer AS "Value" FROM "DocumentSearchFragments" WHERE "DocumentId" = {document.Id}
            """).SingleAsync();
        Assert.Equal(0, count);
    }
}
