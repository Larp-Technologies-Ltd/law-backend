using System.Net;
using System.Text.Json;
using Law.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Law.Api.IntegrationTests;

public sealed class GlossaryScopeEndpointTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    private const string Route = "/api/glossary/scopes";

    [Fact]
    public async Task GetScopes_ReturnsDistinctPairsOrderedByCountryThenLanguage_WithoutRequiringDocuments()
    {
        await fixture.ResetDatabaseAsync();
        var germany = Country.Create("Germany", "dE");
        var switzerland = Country.Create("Switzerland", "cH");
        var austria = Country.Create("Austria", "AT", officialLanguage: "de");
        await fixture.SeedAsync(db =>
        {
            db.AddRange(
                LegalDocument.Create("Civil Code", austria, Topic.Create("Civil law"), "law", content: "Test text"),
                GlossaryTerm.Create("Court", "Germany in English", germany, "eN"),
                GlossaryTerm.Create("Court", "Germany in German", germany, "DE"),
                GlossaryTerm.Create("Court", "Switzerland in French", switzerland, "Fr"),
                GlossaryTerm.Create("Court", "Switzerland in German", switzerland, "dE"),
                GlossaryTerm.Create("Appeal", "Another Swiss term in German", switzerland, "de"));
            return Task.CompletedTask;
        });
        await SeedLegacyTermAsync();
        fixture.SqlStatements.Clear();

        Assert.Equal(
            new[] { ("CH", "de"), ("CH", "fr"), ("DE", "de"), ("DE", "en") },
            await GetScopesAsync());

        var sql = Assert.Single(fixture.SqlStatements);
        Assert.Contains("SELECT DISTINCT", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"Term\"", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("\"Definition\"", sql, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetScopes_EmptyDatabase_ReturnsEmptyJsonArray()
    {
        await fixture.ResetDatabaseAsync();

        Assert.Empty(await GetScopesAsync());
    }

    [Fact]
    public async Task GetScopes_OnlyLegacyTerm_ReturnsEmptyJsonArray()
    {
        await fixture.ResetDatabaseAsync();
        await SeedLegacyTermAsync();

        Assert.Empty(await GetScopesAsync());
    }

    private Task SeedLegacyTermAsync() => fixture.SeedAsync(db => db.Database.ExecuteSqlAsync($"""
        INSERT INTO "GlossaryTerms" ("Id", "Term", "Definition", "CreatedAtUtc", "CountryId", "Language")
        VALUES ({Guid.NewGuid()}, 'Legacy term', 'Unscoped definition', {DateTimeOffset.UtcNow}, NULL, NULL)
        """));

    private async Task<(string Country, string Language)[]> GetScopesAsync()
    {
        using var response = await fixture.Client.GetAsync(Route);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        await using var stream = await response.Content.ReadAsStreamAsync();
        using var body = await JsonDocument.ParseAsync(stream);
        Assert.Equal(JsonValueKind.Array, body.RootElement.ValueKind);

        return body.RootElement.EnumerateArray().Select(scope =>
        {
            Assert.Equal(JsonValueKind.Object, scope.ValueKind);
            Assert.Equal(new[] { "country", "language" },
                scope.EnumerateObject().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal));
            var country = scope.GetProperty("country");
            var language = scope.GetProperty("language");
            Assert.Equal(JsonValueKind.String, country.ValueKind);
            Assert.Equal(JsonValueKind.String, language.ValueKind);
            return (country.GetString()!, language.GetString()!);
        }).ToArray();
    }
}
