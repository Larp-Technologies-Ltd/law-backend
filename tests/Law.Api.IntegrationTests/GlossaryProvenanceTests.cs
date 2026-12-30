using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Law.Domain.Entities;
using Law.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Law.Api.IntegrationTests;

public sealed class GlossaryProvenanceTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    private const string Route = "/api/glossary";
    private const string Scope = "?country=CA&language=en";
    private const string SourceUrl = "https://example.com/glossary";
    private const string SourceReference = "Section 2(a)";
    private const string PreviousMigration = "20261230213734_AddDocumentRevisions";
    private const string ProvenanceMigration = "20261230215025_AddGlossaryProvenance";

    [Fact]
    public async Task ListAndDetail_ReturnExactProvenanceOrExplicitNullsWithinScope()
    {
        await fixture.ResetDatabaseAsync();
        var country = Country.Create("Canada", "CA");
        var sourced = GlossaryTerm.Create("Appeal", "Review of a decision", country, "en");
        var unreferenced = GlossaryTerm.Create("Court", "Body that hears cases", country, "en");
        await SeedAsync(sourced, unreferenced);
        var url = SourceUrl.PadRight(2048, 'a');
        var reference = SourceReference.PadRight(256, 'x');
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await UpdateSourceAsync(db, sourced.Id, url, reference));

        var page = await fixture.Client.GetFromJsonAsync<JsonElement>($"{Route}{Scope}");
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Collection(page.GetProperty("items").EnumerateArray(),
            item => AssertEntry(item, sourced, url, reference),
            item => AssertEntry(item, unreferenced, null, null));

        AssertEntry(await fixture.Client.GetFromJsonAsync<JsonElement>($"{Route}/{sourced.Id}{Scope}"),
            sourced, url, reference);
        AssertEntry(await fixture.Client.GetFromJsonAsync<JsonElement>($"{Route}/{unreferenced.Id}{Scope}"),
            unreferenced, null, null);

        const string otherLanguage = "?country=CA&language=fr";
        var empty = await fixture.Client.GetFromJsonAsync<JsonElement>($"{Route}{otherLanguage}");
        Assert.Equal(0, empty.GetProperty("total").GetInt32());
        Assert.Empty(empty.GetProperty("items").EnumerateArray());
        using var hidden = await fixture.Client.GetAsync($"{Route}/{sourced.Id}{otherLanguage}");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    [Theory]
    [InlineData(SourceUrl, null, false)]
    [InlineData(null, SourceReference, false)]
    [InlineData(SourceUrl, " \t ", false)]
    [InlineData("not a URL", SourceReference, false)]
    [InlineData(SourceUrl, SourceReference, true)]
    public async Task Database_RejectsInvalidProvenance(string? url, string? reference, bool unscoped)
    {
        var term = await ResetAndSeedAsync();
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (unscoped)
        {
            Assert.Equal(1, await db.Database.ExecuteSqlAsync($"""
                UPDATE "GlossaryTerms" SET "CountryId" = NULL, "Language" = NULL WHERE "Id" = {term.Id}
                """));
        }

        var failure = await Assert.ThrowsAsync<PostgresException>(() => UpdateSourceAsync(db, term.Id, url, reference));
        Assert.Equal(PostgresErrorCodes.CheckViolation, failure.SqlState);
    }

    [Theory]
    [InlineData(2049, 256)]
    [InlineData(2048, 257)]
    public async Task Database_RejectsProvenanceOverFieldLimits(int urlLength, int referenceLength)
    {
        var term = await ResetAndSeedAsync();
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var failure = await Assert.ThrowsAsync<PostgresException>(() => UpdateSourceAsync(
            db, term.Id, SourceUrl.PadRight(urlLength, 'a'), SourceReference.PadRight(referenceLength, 'x')));
        Assert.Contains(failure.SqlState,
            new[] { PostgresErrorCodes.StringDataRightTruncation, PostgresErrorCodes.CheckViolation });
    }

    [Fact]
    public async Task EditingSourcedTerm_ClearsSourceOnlyWhenTheValueChanges()
    {
        var term = await ResetAndSeedAsync();
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await UpdateSourceAsync(db, term.Id, SourceUrl, SourceReference));

        var saved = await db.GlossaryTerms.SingleAsync(value => value.Id == term.Id);
        saved.RenameTerm($"  {term.Term} ");
        saved.ChangeDefinition($" {term.Definition} ");
        Assert.Equal(SourceUrl, saved.SourceUrl);
        Assert.Equal(SourceReference, saved.SourceReference);

        saved.ChangeDefinition("A new test definition.");
        await db.SaveChangesAsync();

        var detail = await fixture.Client.GetFromJsonAsync<JsonElement>($"{Route}/{term.Id}{Scope}");
        Assert.Equal("A new test definition.", detail.GetProperty("definition").GetString());
        AssertSource(detail, null, null);
    }

    [Fact]
    public async Task Migration_PreservesOldDefinitionAndOnlyAllowsRollbackWithoutProvenance()
    {
        await fixture.ResetDatabaseAsync();
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var migrator = db.GetService<IMigrator>();
        var countryId = Guid.NewGuid();
        var termId = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow;
        const string definition = "Definition stored before the migration";

        try
        {
            await migrator.MigrateAsync(PreviousMigration);
            Assert.Equal(PreviousMigration, (await db.Database.GetAppliedMigrationsAsync()).Last());
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "Countries" ("Id", "Name", "Code", "CreatedAtUtc")
                VALUES ({countryId}, 'Canada', 'CA', {createdAt});
                INSERT INTO "GlossaryTerms" ("Id", "Term", "Definition", "CountryId", "Language", "CreatedAtUtc")
                VALUES ({termId}, 'Court', {definition}, {countryId}, 'en', {createdAt});
                """);

            await migrator.MigrateAsync();
            var detail = await fixture.Client.GetFromJsonAsync<JsonElement>($"{Route}/{termId}{Scope}");
            Assert.Equal(definition, detail.GetProperty("definition").GetString());
            AssertSource(detail, null, null);

            await migrator.MigrateAsync(PreviousMigration);
            Assert.Equal(PreviousMigration, (await db.Database.GetAppliedMigrationsAsync()).Last());
            var restored = await db.Database.SqlQuery<string>($"""
                SELECT "Definition" AS "Value" FROM "GlossaryTerms" WHERE "Id" = {termId}
                """).SingleAsync();
            Assert.Equal(definition, restored);

            await migrator.MigrateAsync();
            Assert.Equal(1, await UpdateSourceAsync(db, termId, SourceUrl, SourceReference));
            var rollback = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(PreviousMigration));
            Assert.Contains("Rollback would lose glossary sources", rollback.MessageText);
            Assert.Equal(ProvenanceMigration, (await db.Database.GetAppliedMigrationsAsync()).Last());

            var retained = await fixture.Client.GetFromJsonAsync<JsonElement>($"{Route}/{termId}{Scope}");
            Assert.Equal(definition, retained.GetProperty("definition").GetString());
            AssertSource(retained, SourceUrl, SourceReference);
        }
        finally
        {
            await migrator.MigrateAsync();
            await fixture.ResetDatabaseAsync();
        }
    }

    private async Task<GlossaryTerm> ResetAndSeedAsync()
    {
        await fixture.ResetDatabaseAsync();
        var term = GlossaryTerm.Create("Appeal", "Review of a decision", Country.Create("Canada", "CA"), "en");
        await SeedAsync(term);
        return term;
    }

    private Task SeedAsync(params GlossaryTerm[] terms) => fixture.SeedAsync(db =>
    {
        db.GlossaryTerms.AddRange(terms);
        return Task.CompletedTask;
    });

    private static Task<int> UpdateSourceAsync(AppDbContext db, Guid id, string? url, string? reference) =>
        db.Database.ExecuteSqlAsync($"""
            UPDATE "GlossaryTerms"
            SET "SourceUrl" = {url}, "SourceReference" = {reference}
            WHERE "Id" = {id}
            """);

    private static void AssertEntry(JsonElement entry, GlossaryTerm term, string? url, string? reference)
    {
        Assert.Equal(term.Id, entry.GetProperty("id").GetGuid());
        Assert.Equal(term.Term, entry.GetProperty("term").GetString());
        Assert.Equal(term.Definition, entry.GetProperty("definition").GetString());
        Assert.Equal("CA", entry.GetProperty("country").GetString());
        Assert.Equal("en", entry.GetProperty("language").GetString());
        AssertSource(entry, url, reference);
    }

    private static void AssertSource(JsonElement entry, string? url, string? reference)
    {
        // GetProperty distinguishes an explicit JSON null from an omitted field.
        Assert.Equal(url, entry.GetProperty("sourceUrl").GetString());
        Assert.Equal(reference, entry.GetProperty("sourceReference").GetString());
    }
}
