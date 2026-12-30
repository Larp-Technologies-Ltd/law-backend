using System.Net;
using System.Net.Http.Json;
using Law.Domain.Entities;

namespace Law.Api.IntegrationTests;

public sealed class GlossaryEndpointTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    private const string Route = "/api/glossary";
    private const string Scope = "?country=CA&language=en";

    private sealed record Entry(Guid Id, string Term, string Definition, string Country, string Language);
    private sealed record GlossaryPage(Entry[] Items, int Total, int Page, int PageSize);

    [Fact]
    public async Task ListAndDetail_NormalizeScopeAndIsolateIdenticalTerms()
    {
        await fixture.ResetDatabaseAsync();
        var canada = Country.Create("Canada", "CA");
        var france = Country.Create("France", "FR");
        var local = GlossaryTerm.Create("Court", "Canadian English", canada, "en");
        var translated = GlossaryTerm.Create("Court", "Canadian French", canada, "fr");
        var foreign = GlossaryTerm.Create("Court", "French jurisdiction", france, "en");
        await SeedAsync(local, translated, foreign);

        const string query = "?country=%20cA%20&language=%20En%20";
        var expected = new Entry(local.Id, "Court", "Canadian English", "CA", "en");
        var page = await GetPageAsync(query);
        Assert.Equal((1, 1, 20), (page.Total, page.Page, page.PageSize));
        Assert.Equal(expected, Assert.Single(page.Items));
        Assert.Equal(expected, await fixture.Client.GetFromJsonAsync<Entry>($"{Route}/{local.Id}{query}"));

        var french = await GetPageAsync("?country=CA&language=fr");
        Assert.Equal(new Entry(translated.Id, "Court", "Canadian French", "CA", "fr"), Assert.Single(french.Items));
        Assert.Equal(new Entry(foreign.Id, "Court", "French jurisdiction", "FR", "en"),
            await fixture.Client.GetFromJsonAsync<Entry>($"{Route}/{foreign.Id}?country=FR&language=en"));

        foreach (var id in new[] { translated.Id, foreign.Id, Guid.NewGuid() })
        {
            using var response = await fixture.Client.GetAsync($"{Route}/{id}{query}");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Fact]
    public async Task List_EmptyDatabase_ReturnsEmptyDefaultPage()
    {
        await fixture.ResetDatabaseAsync();
        var page = await GetPageAsync(Scope);
        Assert.Equal((0, 1, 20), (page.Total, page.Page, page.PageSize));
        Assert.Empty(page.Items);
    }

    [Theory]
    [InlineData("language=en")]
    [InlineData("country=CA")]
    [InlineData("country=&language=en")]
    [InlineData("country=CA&language=")]
    [InlineData("country=%20%20&language=en")]
    [InlineData("country=CA&language=%20%20")]
    [InlineData("country=C&language=en")]
    [InlineData("country=CA&language=e")]
    [InlineData("country=CAN&language=en")]
    [InlineData("country=CA&language=eng")]
    [InlineData("country=C1&language=en")]
    [InlineData("country=CA&language=e1")]
    [InlineData("country=РУ&language=en")]
    [InlineData("country=CA&language=ру")]
    public async Task ListAndDetail_RejectMissingOrInvalidScope(string query)
    {
        await fixture.ResetDatabaseAsync();
        await AssertBadRequestAsync($"{Route}?{query}");
        await AssertBadRequestAsync($"{Route}/{Guid.NewGuid()}?{query}");
    }

    [Theory]
    [InlineData("tRaCt", "Contract law")]
    [InlineData("%", "Rate%limit")]
    [InlineData("_", "Tax_code")]
    [InlineData("\\", "Act\\section")]
    public async Task List_SearchesLiteralSubstringOnlyInTerm(string query, string match)
    {
        await fixture.ResetDatabaseAsync();
        var canada = Country.Create("Canada", "CA");
        var target = GlossaryTerm.Create(match, "Target", canada, "en");
        await SeedAsync(
            target,
            GlossaryTerm.Create("Other", $"Definition contains {query}", canada, "en"),
            GlossaryTerm.Create(match, "Other language", canada, "fr"));

        var page = await GetPageAsync($"{Scope}&q=%20{Uri.EscapeDataString(query)}%20");
        Assert.Equal(1, page.Total);
        Assert.Equal(target.Id, Assert.Single(page.Items).Id);
    }

    [Fact]
    public async Task List_AppliesQueryLengthLimitAfterTrimming()
    {
        await fixture.ResetDatabaseAsync();
        var term = new string('a', 256);
        await SeedAsync(GlossaryTerm.Create(term, "Definition", Country.Create("Canada", "CA"), "en"));

        var page = await GetPageAsync($"{Scope}&q=%20{term}%20&pageSize=100");
        Assert.Equal(100, page.PageSize);
        Assert.Equal(term, Assert.Single(page.Items).Term);
        await AssertBadRequestAsync($"{Route}{Scope}&q={term}b");
    }

    [Fact]
    public async Task List_PagesOrderedMatchesAndKeepsFilteredTotalBeyondLastPage()
    {
        await fixture.ResetDatabaseAsync();
        var canada = Country.Create("Canada", "CA");
        await SeedAsync(
            GlossaryTerm.Create("Tax law", "Tax", canada, "en"),
            GlossaryTerm.Create("Appeal", "Unrelated", canada, "en"),
            GlossaryTerm.Create("Civil law", "Civil", canada, "en"));
        fixture.SqlStatements.Clear();

        var query = $"{Scope}&q=law&pageSize=1";
        var first = await GetPageAsync($"{query}&page=1");
        Assert.Equal((2, 1, 1), (first.Total, first.Page, first.PageSize));
        Assert.Equal("Civil law", Assert.Single(first.Items).Term);
        // Equal terms are unique within a scope, so the tie-breaker is observable only in SQL.
        Assert.Contains(fixture.SqlStatements, sql => System.Text.RegularExpressions.Regex.IsMatch(
            sql, """ORDER BY\s+(?:\w+\.)?"Term"(?: ASC)?,\s*(?:\w+\.)?"Id"(?! DESC)"""));

        var second = await GetPageAsync($"{query}&page=2");
        Assert.Equal((2, 2, 1), (second.Total, second.Page, second.PageSize));
        Assert.Equal("Tax law", Assert.Single(second.Items).Term);

        var beyond = await GetPageAsync($"{query}&page=3");
        Assert.Equal((2, 3, 1), (beyond.Total, beyond.Page, beyond.PageSize));
        Assert.Empty(beyond.Items);

        var none = await GetPageAsync($"{Scope}&q=missing");
        Assert.Equal(0, none.Total);
        Assert.Empty(none.Items);
    }

    [Theory]
    [InlineData("q=%00")]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=2147483647&pageSize=2")]
    public async Task List_RejectsInvalidQueryParameters(string query)
    {
        await fixture.ResetDatabaseAsync();
        await AssertBadRequestAsync($"{Route}{Scope}&{query}");
    }

    private Task SeedAsync(params GlossaryTerm[] terms) => fixture.SeedAsync(db =>
    {
        db.GlossaryTerms.AddRange(terms);
        return Task.CompletedTask;
    });

    private async Task<GlossaryPage> GetPageAsync(string query) =>
        (await fixture.Client.GetFromJsonAsync<GlossaryPage>($"{Route}{query}"))!;

    private async Task AssertBadRequestAsync(string url)
    {
        using var response = await fixture.Client.GetAsync(url);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
