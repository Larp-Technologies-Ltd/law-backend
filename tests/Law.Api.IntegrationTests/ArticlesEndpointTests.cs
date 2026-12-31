using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace Law.Api.IntegrationTests;

public sealed class ArticlesEndpointTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>, IAsyncLifetime
{
    private const string Route = "/api/articles";

    public async Task InitializeAsync()
    {
        await fixture.SeedAsync(db => db.Database.ExecuteSqlRawAsync("""TRUNCATE TABLE "Articles";"""));
        fixture.SqlStatements.Clear();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Evidence_RequiresExistingTranslationAndExactClaim()
    {
        await SeedAsync(new Article("access-restrictions", "en"));
        const string route = Route + "/access-restrictions/evidence";
        Assert.Empty((await GetOkJsonAsync(route)).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await fixture.Client.GetAsync(route + "?language=ru")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.GetAsync(route + "?language=de")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.GetAsync(Route + "/Bad_slug/evidence")).StatusCode);
    }

    [Theory]
    [InlineData("", "en")]
    [InlineData("?language=%20uK%20", "uk")]
    [InlineData("?language=%20RU%20", "ru")]
    [InlineData("?language=%20eN%20", "en")]
    public async Task ListAndDetail_SelectExactLanguageAndReturnTheirOwnFields(string query, string language)
    {
        const string slug = "legal-guide";
        var translations = new[] { new Article(slug, "en"), new Article(slug, "ru"), new Article(slug, "uk") };
        await SeedAsync(translations);
        var expected = Assert.Single(translations, article => article.Language == language);

        var page = await GetOkJsonAsync($"{Route}{query}");
        AssertListItem(Assert.Single(AssertPage(page, 1, 1, 20)), expected);

        var detail = await GetOkJsonAsync($"{Route}/{slug}{query}");
        AssertProperties(detail, "body", "language", "slug", "sourceReference", "sourceUrl", "summary", "title");
        AssertSummaryValues(detail, expected);
        Assert.Equal(expected.Body, detail.GetProperty("body").GetString());
        Assert.Equal(expected.SourceUrl, detail.GetProperty("sourceUrl").GetString());
        Assert.Equal(expected.SourceReference, detail.GetProperty("sourceReference").GetString());
    }

    [Fact]
    public async Task List_PagesBySlugAndCountsOnlyRequestedLanguage_WithoutReadingBody()
    {
        var last = new Article("zulu-guide", "uk");
        var first = new Article("alpha-guide", "uk");
        var second = new Article("middle-guide", "uk");
        await SeedAsync(last, first, new Article(first.Slug, "en"), second, new Article("early-guide", "ru"));
        fixture.SqlStatements.Clear();

        const string query = "?language=uk";
        var full = await GetOkJsonAsync($"{Route}{query}&page=1&pageSize=20");
        Assert.Collection(AssertPage(full, 3, 1, 20),
            item => AssertListItem(item, first),
            item => AssertListItem(item, second),
            item => AssertListItem(item, last));

        var firstPage = await GetOkJsonAsync($"{Route}{query}&page=1&pageSize=2");
        Assert.Collection(AssertPage(firstPage, 3, 1, 2),
            item => AssertListItem(item, first),
            item => AssertListItem(item, second));

        var secondPage = await GetOkJsonAsync($"{Route}{query}&page=2&pageSize=2");
        AssertListItem(Assert.Single(AssertPage(secondPage, 3, 2, 2)), last);

        var beyond = await GetOkJsonAsync($"{Route}{query}&page=3&pageSize=2");
        Assert.Empty(AssertPage(beyond, 3, 3, 2));

        var queries = fixture.SqlStatements
            .Where(sql => sql.Contains("\"Articles\"", StringComparison.Ordinal))
            .ToArray();
        Assert.All(queries, sql => Assert.DoesNotContain("\"Body\"", sql, StringComparison.Ordinal));
        Assert.Contains(queries, sql => Regex.IsMatch(sql,
            """\bORDER BY\s+(?:\w+\.)?"Slug"(?!\s+DESC\b)""", RegexOptions.IgnoreCase));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public async Task List_EmptyTableReturnsEmptyPageAtSupportedSizeBoundaries(int pageSize)
    {
        var page = await GetOkJsonAsync($"{Route}?page=1&pageSize={pageSize}");
        Assert.Empty(AssertPage(page, 0, 1, pageSize));
    }

    [Fact]
    public async Task ListAndDetail_DoNotFallBackWhenRequestedTranslationIsMissing()
    {
        await SeedAsync(new Article("uk-only", "uk"), new Article("en-only", "en"));

        var page = await GetOkJsonAsync($"{Route}?language=ru");
        Assert.Empty(AssertPage(page, 0, 1, 20));
        await AssertStatusAsync($"{Route}/uk-only?language=en", HttpStatusCode.NotFound);
        await AssertStatusAsync($"{Route}/uk-only", HttpStatusCode.NotFound);
        await AssertStatusAsync($"{Route}/missing?language=uk", HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("")]
    [InlineData("%20%20")]
    [InlineData("fr")]
    [InlineData("uk-UA")]
    [InlineData("u1")]
    public async Task ListAndDetail_RejectUnsupportedOrMalformedLanguage(string language)
    {
        await SeedAsync(new Article("legal-guide", "uk"));
        await AssertStatusAsync($"{Route}?language={language}", HttpStatusCode.BadRequest);
        await AssertStatusAsync($"{Route}/legal-guide?language={language}", HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("bad_slug")]
    [InlineData("bad.slug")]
    [InlineData("bad%20slug")]
    [InlineData("Bad-slug")]
    [InlineData("-bad-slug")]
    [InlineData("bad-slug-")]
    [InlineData("bad--slug")]
    public Task Detail_RejectsMalformedSlug(string slug) =>
        AssertStatusAsync($"{Route}/{slug}?language=uk", HttpStatusCode.BadRequest);

    [Fact]
    public async Task Detail_AcceptsSlugAtLengthBoundariesAndRejectsOneOver()
    {
        var shortest = new Article("1", "en");
        var longest = new Article(new string('a', 128), "en");
        await SeedAsync(shortest, longest);

        AssertSummaryValues(await GetOkJsonAsync($"{Route}/{shortest.Slug}"), shortest);
        AssertSummaryValues(await GetOkJsonAsync($"{Route}/{longest.Slug}"), longest);
        await AssertStatusAsync($"{Route}/{longest.Slug}a", HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("page=abc")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("pageSize=abc")]
    [InlineData("page=2147483647&pageSize=2")]
    public Task List_RejectsInvalidPagination(string query) =>
        AssertStatusAsync($"{Route}?language=uk&{query}", HttpStatusCode.BadRequest);

    private Task SeedAsync(params Article[] articles) => fixture.SeedAsync(async db =>
    {
        foreach (var article in articles)
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "Articles"
                    ("Id", "CreatedAtUtc", "Slug", "Language", "Title", "Summary", "Body", "SourceUrl", "SourceReference")
                VALUES
                    ({Guid.NewGuid()}, {DateTimeOffset.UtcNow}, {article.Slug}, {article.Language}, {article.Title},
                     {article.Summary}, {article.Body}, {article.SourceUrl}, {article.SourceReference})
                """);
        }
    });

    private async Task<JsonElement> GetOkJsonAsync(string url)
    {
        using var response = await fixture.Client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.Clone();
    }

    private async Task AssertStatusAsync(string url, HttpStatusCode expected)
    {
        using var response = await fixture.Client.GetAsync(url);
        Assert.Equal(expected, response.StatusCode);
    }

    private static JsonElement[] AssertPage(JsonElement page, int total, int number, int size)
    {
        AssertProperties(page, "items", "page", "pageSize", "total");
        Assert.Equal(total, page.GetProperty("total").GetInt32());
        Assert.Equal(number, page.GetProperty("page").GetInt32());
        Assert.Equal(size, page.GetProperty("pageSize").GetInt32());
        return page.GetProperty("items").EnumerateArray().ToArray();
    }

    private static void AssertListItem(JsonElement item, Article expected)
    {
        AssertProperties(item, "language", "slug", "summary", "title");
        AssertSummaryValues(item, expected);
    }

    private static void AssertSummaryValues(JsonElement item, Article expected)
    {
        Assert.Equal(expected.Slug, item.GetProperty("slug").GetString());
        Assert.Equal(expected.Language, item.GetProperty("language").GetString());
        Assert.Equal(expected.Title, item.GetProperty("title").GetString());
        Assert.Equal(expected.Summary, item.GetProperty("summary").GetString());
    }

    private static void AssertProperties(JsonElement value, params string[] expectedNames)
    {
        Assert.Equal(expectedNames, value.EnumerateObject().Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal));
    }

    private sealed record Article(string Slug, string Language)
    {
        public string Body { get; init; } = $"{Language}/{Slug} full text";
        public string Title => $"{Language}/{Slug} title";
        public string Summary => $"{Language}/{Slug} summary";
        public string SourceUrl => $"https://example.org/{Language}/{Slug}";
        public string SourceReference => $"{Language}/{Slug}, section 1";
    }
}
