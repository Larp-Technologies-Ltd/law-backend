using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Law.Application.AIGateway;
using Law.Domain.Entities;
using Law.Infrastructure.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Law.Api.IntegrationTests;

public sealed class AiArticleSearchTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>, IAsyncLifetime
{
    private const string Query = "Information request";
    private const string SourceUrl = "https://zakon.rada.gov.ua/laws/show/2939-17#Text";
    private const string LegalText = "An information request may be submitted in writing.";
    private readonly Article _article = Article.Create(
        "information-request", "en", "Information request guide", "How to submit an information request.",
        "Describe the records you need in your information request. Include your contact details.",
        SourceUrl, "Article 19");

    public async Task InitializeAsync()
    {
        using var scope = fixture.Services.CreateScope();
        Assert.IsType<StubAIGateway>(scope.ServiceProvider.GetRequiredService<IAIGateway>());
        await fixture.ResetDatabaseAsync();
        await fixture.SeedAsync(async db =>
        {
            await db.Database.ExecuteSqlRawAsync("""TRUNCATE TABLE "Articles";""");
            db.Add(_article);
        });
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ask_WhenNoDocumentMatches_ReturnsEditorialExcerptWithoutCitations(bool unrelatedDocument)
    {
        if (unrelatedDocument)
            await SeedDocumentAsync("Traffic rules", "Drivers must observe speed limits.");

        using var response = await AskAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(root.GetProperty("sources").EnumerateArray());
        Assert.Empty(root.GetProperty("claims").EnumerateArray());
        Assert.Equal("library", root.GetProperty("model").GetString());
        var excerpt = AssertRelatedArticle(root);
        Assert.Contains(excerpt, root.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString());
    }

    [Theory]
    [InlineData("PL", "en", false, Query)]
    [InlineData(null, "en", false, Query)]
    [InlineData("UA", "en", true, Query)]
    [InlineData("UA", "uk", false, Query)]
    [InlineData("UA", "en", false, "zxqvbnm")]
    public async Task Ask_WithoutEligibleArticleOrDocuments_ReturnsNotFound(
        string? country, string language, bool withTopic, string query)
    {
        using var response = await AskAsync(country, language, withTopic, query);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Ask_FindsMatchNearEndOfLongArticle()
    {
        var body = string.Concat(Enumerable.Repeat("Preamble. ", 350)) + "Employment";
        await fixture.SeedAsync(db =>
        {
            db.Add(Article.Create("work", "en", "Work", "Work.", body, SourceUrl, "Article 1"));
            return Task.CompletedTask;
        });
        using var response = await AskAsync(query: "Employment");
        response.EnsureSuccessStatusCode();
        var root = await response.Content.ReadFromJsonAsync<JsonElement>();
        var excerpt = root.GetProperty("relatedArticles")[0].GetProperty("excerpt").GetString();
        Assert.NotNull(excerpt);
        Assert.EndsWith("Employment", excerpt);
        Assert.Contains(excerpt, body);
    }

    [Fact]
    public async Task Ask_ExcludesUnlistedUrlsBeforeRankingAndLimitsTiesBySlug()
    {
        await fixture.SeedAsync(db =>
        {
            foreach (var slug in new[] { "a", "b", "c", "d", "e", "f", "g" })
            {
                var url = string.CompareOrdinal(slug, "d") < 0
                    ? SourceUrl.Replace("gov.ua/", "gov.ua.example.org/", StringComparison.Ordinal)
                    : SourceUrl;
                db.Add(Article.Create(slug, "en", "Rent", "Rent.", "Rent.", url, "Article 1"));
            }
            return Task.CompletedTask;
        });
        using var response = await AskAsync(query: "Rent");
        response.EnsureSuccessStatusCode();
        var root = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(["d", "e", "f"], root.GetProperty("relatedArticles").EnumerateArray()
            .Select(a => a.GetProperty("slug").GetString()!).ToArray());
    }

    [Fact]
    public async Task Ask_WhenBothMatch_KeepsDocumentCitationSeparateFromArticle()
    {
        var document = await SeedDocumentAsync("Information request procedure", LegalText);

        using var response = await AskAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = await response.Content.ReadFromJsonAsync<JsonElement>();
        var source = Assert.Single(root.GetProperty("sources").EnumerateArray());
        Assert.Equal(document.Id, source.GetProperty("documentId").GetGuid());
        Assert.NotEqual(Guid.Empty, source.GetProperty("citationId").GetGuid());
        Assert.Equal(LegalText, source.GetProperty("excerpt").GetString());
        Assert.False(source.GetProperty("verifiedSnapshot").GetBoolean());
        AssertRelatedArticle(root);
    }

    private string AssertRelatedArticle(JsonElement root)
    {
        var article = Assert.Single(root.GetProperty("relatedArticles").EnumerateArray());
        Assert.Equal(_article.Slug, article.GetProperty("slug").GetString());
        Assert.Equal(_article.Language, article.GetProperty("language").GetString());
        Assert.Equal(_article.Title, article.GetProperty("title").GetString());
        Assert.Equal(_article.SourceUrl, article.GetProperty("sourceUrl").GetString());
        Assert.Equal(_article.SourceReference, article.GetProperty("sourceReference").GetString());
        var excerpt = article.GetProperty("excerpt").GetString();
        Assert.False(string.IsNullOrWhiteSpace(excerpt));
        Assert.StartsWith(excerpt, _article.Body, StringComparison.Ordinal);
        return excerpt;
    }

    private Task<HttpResponseMessage> AskAsync(
        string? country = "UA", string language = "en", bool withTopic = false, string query = Query)
    {
        var request = new Dictionary<string, object>
        {
            ["model"] = "stub",
            ["interfaceLanguage"] = language,
            ["messages"] = new[] { new { role = "user", content = query } }
        };
        if (country is not null)
            request["country"] = country;
        if (withTopic)
            request["topic"] = Guid.NewGuid();
        return fixture.Client.PostAsJsonAsync("/api/ai/ask", request);
    }

    private async Task<LegalDocument> SeedDocumentAsync(string title, string content)
    {
        var document = LegalDocument.Create(title, Country.Create("Ukraine", "UA"),
            Topic.Create("Public law"), "Law", content: content);
        await fixture.SeedAsync(db =>
        {
            db.Add(document);
            return Task.CompletedTask;
        });
        return document;
    }
}
