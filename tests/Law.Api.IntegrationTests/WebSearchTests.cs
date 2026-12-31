using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Law.Application.AIGateway;
using Law.Application.Library;
using Law.Domain.Entities;
using Law.Infrastructure.AI;
using Law.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Law.Api.IntegrationTests;

public sealed class WebSearchTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>, IAsyncLifetime
{
    private const string Query = "публічні дані & реєстри";
    private const string Question = "Information request";
    private readonly SearchSpy _search = new();
    private readonly GatewaySpy _gateway = new();

    public async Task InitializeAsync()
    {
        await fixture.ResetDatabaseAsync();
        await fixture.SeedAsync(db => db.Database.ExecuteSqlRawAsync("""TRUNCATE TABLE "Articles";"""));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("uk-UA", "uk")]
    [InlineData("en", "en")]
    public async Task Ask_OnlySendsExplicitQueryAndLanguage_ReturnsExternalReferencesWithoutGeneration(
        string language, string expectedLanguage)
    {
        using var response = await AskAsync(Query, language: language);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((Query, expectedLanguage), Assert.Single(_search.Calls));
        Assert.Equal(0, _gateway.Calls);
        var root = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("web", root.GetProperty("model").GetString());
        Assert.Empty(root.GetProperty("claims").EnumerateArray());
        Assert.Empty(root.GetProperty("sources").EnumerateArray());
        var external = Assert.Single(root.GetProperty("externalSources").EnumerateArray());
        Assert.Equal("Registry", external.GetProperty("title").GetString());
        Assert.Equal("https://example.org/registry", external.GetProperty("url").GetString());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(256)]
    public async Task Ask_AcceptsQueryAtBothLimits(int length)
    {
        var query = new string('x', length);
        using var response = await AskAsync(query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(query, Assert.Single(_search.Calls).Query);
    }

    [Theory]
    [InlineData("", "UA", false)]
    [InlineData("   ", "UA", false)]
    [InlineData("a\nb", "UA", false)]
    [InlineData("a\u0000b", "UA", false)]
    [InlineData(Query, "PL", false)]
    [InlineData(Query, "UA", true)]
    public async Task Ask_RejectsInvalidQueryOrScopeBeforeSearch(string query, string country, bool topic)
    {
        using var response = await AskAsync(query, country, topic);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_search.Calls);
        Assert.Equal(0, _gateway.Calls);
    }

    [Fact]
    public async Task Ask_RejectsQueryOverLimit()
    {
        using var response = await AskAsync(new string('x', 257));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_search.Calls);
    }

    [Fact]
    public async Task Ask_OmittedQueryNeverTriggersSearch()
    {
        using var response = await AskAsync(null);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(_search.Calls);
        Assert.Equal(0, _gateway.Calls);
    }

    [Fact]
    public async Task Ask_EmptySearchReturnsNotFound()
    {
        _search.Results = [];
        using var response = await AskAsync(Query);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Single(_search.Calls);
        Assert.Equal(0, _gateway.Calls);
    }

    [Fact]
    public async Task Ask_UnconfiguredSearchReturnsServiceUnavailable()
    {
        using var response = await AskAsync(Query, configured: false);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(0, _gateway.Calls);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task Ask_LocalMatchPreventsWebSearch(bool document, bool generatesAnswer)
    {
        _gateway.GeneratesAnswer = generatesAnswer;
        await fixture.SeedAsync(db =>
        {
            if (document)
                db.Add(LegalDocument.Create(Question, Country.Create("Ukraine", "UA"),
                    Topic.Create("Public law"), "Law", content: "An information request may be submitted in writing."));
            else
                db.Add(Article.Create("information-request", "en", Question, "Information request guide.",
                    "Submit an information request in writing.", "https://zakon.rada.gov.ua/laws/show/2939-17#Text",
                    "Article 19"));
            return Task.CompletedTask;
        });

        using var response = await AskAsync(Query);
        Assert.Empty(_search.Calls);
        Assert.Equal(document ? 1 : 0, _gateway.Calls);
        if (document && !generatesAnswer)
            return;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Single(root.GetProperty(document ? "sources" : "relatedArticles").EnumerateArray());
    }

    [Fact]
    public async Task Ask_WithoutCountryStillChecksArticlesBeforeSendingExplicitSearch()
    {
        await fixture.SeedAsync(db =>
        {
            db.Add(Article.Create("information-request", "en", Question, "Information request guide.",
                "Submit an information request in writing.", "https://zakon.rada.gov.ua/laws/show/2939-17#Text",
                "Article 19"));
            return Task.CompletedTask;
        });
        using var response = await AskAsync(Query, country: null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(_search.Calls);
    }

    private async Task<HttpResponseMessage> AskAsync(string? query, string? country = "UA",
        bool topic = false, string language = "en", bool configured = true)
    {
        using var scope = fixture.Services.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<AppDbContext>>();
        var connection = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString();
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection);
            builder.UseSetting("AI:Provider", "stub");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.AddScoped(_ => options);
                services.RemoveAll<IAIGateway>();
                services.AddSingleton<IAIGateway>(_gateway);
                services.RemoveAll<IWebSearch>();
                if (configured)
                    services.AddSingleton<IWebSearch>(_search);
            });
        });
        using var client = factory.CreateClient();
        var request = new Dictionary<string, object>
        {
            ["interfaceLanguage"] = language,
            ["messages"] = new[]
            {
                new { role = "user", content = "Private history" },
                new { role = "assistant", content = "Private reply" },
                new { role = "user", content = Question }
            }
        };
        if (query is not null)
            request["webSearchQuery"] = query;
        if (country is not null)
            request["country"] = country;
        if (topic)
            request["topic"] = Guid.NewGuid();
        return await client.PostAsJsonAsync("/api/ai/ask", request);
    }

    private sealed class SearchSpy : IWebSearch
    {
        public List<(string Query, string Language)> Calls { get; } = [];
        public IReadOnlyList<WebReference> Results { get; set; } = [new("Registry", "https://example.org/registry")];

        public Task<IReadOnlyList<WebReference>> SearchAsync(string query, string language, CancellationToken cancellationToken)
        {
            Calls.Add((query, language));
            return Task.FromResult(Results);
        }
    }

    private sealed class GatewaySpy : IAIGateway
    {
        public int Calls { get; private set; }
        public bool GeneratesAnswer { get; set; } = true;

        public Task<AIGatewayResult> GenerateAsync(AIRequest request, IReadOnlyList<RetrievedSource> sources,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            if (!GeneratesAnswer)
                return Task.FromResult(new AIGatewayResult(null, AIGatewayProvider.Stub));
            return new StubAIGateway().GenerateAsync(request, sources, cancellationToken);
        }
    }
}
