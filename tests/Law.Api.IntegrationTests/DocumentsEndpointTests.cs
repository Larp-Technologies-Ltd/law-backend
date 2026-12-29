using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Law.Application.Library;
using Law.Domain.Entities;

namespace Law.Api.IntegrationTests;

public sealed class DocumentsEndpointTests : IClassFixture<LawApiFixture>
{
    private readonly LawApiFixture _fixture;

    public DocumentsEndpointTests(LawApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task GetDocuments_ReturnsPaginatedArrayAndSupportsFilters()
    {
        await _fixture.ResetDatabaseAsync();

        var russia = Country.Create("Russia", "RU");
        var belarus = Country.Create("Belarus", "BY");
        var civilLaw = Topic.Create("Civil law");
        var criminalLaw = Topic.Create("Criminal law");
        var first = LegalDocument.Create("Civil Code", russia, civilLaw, "Code");
        var second = LegalDocument.Create("Criminal Code", russia, criminalLaw, "Code");
        var third = LegalDocument.Create("Civil Code of Belarus", belarus, civilLaw, "Code");

        await _fixture.SeedAsync(db =>
        {
            db.AddRange(russia, belarus, civilLaw, criminalLaw, first, second, third);
            return Task.CompletedTask;
        });

        var paged = await _fixture.Client.GetFromJsonAsync<PagedResponse<DocumentListItemDto>>(
            "/api/documents?page=1&pageSize=2");

        Assert.NotNull(paged);
        Assert.Equal(3, paged!.Total);
        Assert.Equal(1, paged.Page);
        Assert.Equal(2, paged.PageSize);
        Assert.Equal(2, paged.Items.Count);
        Assert.All(paged.Items, item =>
        {
            Assert.NotEqual(Guid.Empty, item.Id);
            Assert.False(string.IsNullOrWhiteSpace(item.Title));
            Assert.False(string.IsNullOrWhiteSpace(item.Country.Code));
            Assert.False(string.IsNullOrWhiteSpace(item.Topic.Name));
        });

        var byCountry = await _fixture.Client.GetFromJsonAsync<PagedResponse<DocumentListItemDto>>(
            "/api/documents?country=ru");
        Assert.NotNull(byCountry);
        Assert.Equal(2, byCountry!.Total);
        Assert.All(byCountry.Items, item => Assert.Equal("RU", item.Country.Code));

        var byTopic = await _fixture.Client.GetFromJsonAsync<PagedResponse<DocumentListItemDto>>(
            $"/api/documents?topic={civilLaw.Id}");
        Assert.NotNull(byTopic);
        Assert.Equal(2, byTopic!.Total);

        var byCountryAndTopic = await _fixture.Client.GetFromJsonAsync<PagedResponse<DocumentListItemDto>>(
            $"/api/documents?country=RU&topic={civilLaw.Id}");
        Assert.NotNull(byCountryAndTopic);
        Assert.Equal(1, byCountryAndTopic!.Total);
        Assert.Equal("Civil Code", byCountryAndTopic.Items[0].Title);

        var invalidCountry = await _fixture.Client.GetAsync("/api/documents?country=INVALID");
        Assert.Equal(HttpStatusCode.BadRequest, invalidCountry.StatusCode);

        var invalidPagination = await _fixture.Client.GetAsync("/api/documents?page=0");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPagination.StatusCode);

        var invalidPageSize = await _fixture.Client.GetAsync("/api/documents?pageSize=101");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPageSize.StatusCode);

        var zeroPageSize = await _fixture.Client.GetAsync("/api/documents?pageSize=0");
        Assert.Equal(HttpStatusCode.BadRequest, zeroPageSize.StatusCode);

        var overflowingPage = await _fixture.Client.GetAsync("/api/documents?page=21474838&pageSize=100");
        Assert.Equal(HttpStatusCode.BadRequest, overflowingPage.StatusCode);

        var invalidTopic = await _fixture.Client.GetAsync("/api/documents?topic=not-a-guid");
        Assert.Equal(HttpStatusCode.BadRequest, invalidTopic.StatusCode);
    }

    [Fact]
    public async Task GetDocumentById_ReturnsFullDetailsOrNotFound()
    {
        await _fixture.ResetDatabaseAsync();

        var country = Country.Create("Russia", "RU", "Россия", "🇷🇺", "Russian");
        var topic = Topic.Create("Civil law");
        var document = LegalDocument.Create(
            "Civil Code",
            country,
            topic,
            "Code",
            "Civil legislation description",
            "Full document content",
            new DateOnly(1994, 11, 30),
            new DateOnly(1995, 1, 1),
            null);
        var lawSource = LawSource.Create(
            "Official portal",
            "https://pravo.gov.ru",
            "Official",
            new DateOnly(2024, 1, 1),
            "State legal portal",
            title: "Official law",
            publisher: "State");
        document.AddLawSource(lawSource);

        await _fixture.SeedAsync(db =>
        {
            db.Add(document);
            return Task.CompletedTask;
        });

        var response = await _fixture.Client.GetAsync($"/api/documents/{document.Id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;

        Assert.Equal(document.Id, root.GetProperty("id").GetGuid());
        Assert.Equal("Civil Code", root.GetProperty("title").GetString());
        Assert.Equal("Civil legislation description", root.GetProperty("description").GetString());
        Assert.Equal("Full document content", root.GetProperty("content").GetString());
        Assert.Equal("Code", root.GetProperty("type").GetString());
        Assert.Equal("1994-11-30", root.GetProperty("adoptedAt").GetString());
        Assert.Equal("1995-01-01", root.GetProperty("effectiveFrom").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("effectiveTo").ValueKind);
        Assert.Equal("RU", root.GetProperty("country").GetProperty("code").GetString());
        Assert.Equal("Россия", root.GetProperty("country").GetProperty("nativeName").GetString());
        Assert.Equal("🇷🇺", root.GetProperty("country").GetProperty("flag").GetString());
        Assert.Equal("Russian", root.GetProperty("country").GetProperty("officialLanguage").GetString());
        Assert.Equal("Civil law", root.GetProperty("topic").GetProperty("name").GetString());

        var sources = root.GetProperty("lawSources");
        Assert.Equal(1, sources.GetArrayLength());
        Assert.Equal("Official portal", sources[0].GetProperty("name").GetString());
        Assert.Equal("https://pravo.gov.ru", sources[0].GetProperty("url").GetString());
        Assert.Equal("Official", sources[0].GetProperty("type").GetString());
        Assert.Equal("State legal portal", sources[0].GetProperty("description").GetString());
        Assert.Equal("Official law", sources[0].GetProperty("title").GetString());
        Assert.Equal("State", sources[0].GetProperty("publisher").GetString());

        var missing = await _fixture.Client.GetAsync($"/api/documents/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task List_ProjectsSummaryInSql_AndPagesDoNotOverlap()
    {
        await _fixture.ResetDatabaseAsync();
        var country = Country.Create("Russia", "RU");
        var topic = Topic.Create("Law");
        var documents = Enumerable.Range(1, 3)
            .Select(index => LegalDocument.Create(
                $"Document {index}", country, topic, "Code", content: new string('x', LegalDocument.ContentMaxLength)))
            .ToArray();

        await _fixture.SeedAsync(db =>
        {
            db.AddRange(documents);
            return Task.CompletedTask;
        });
        _fixture.SqlStatements.Clear();

        var first = await _fixture.Client.GetFromJsonAsync<PagedResponse<DocumentListItemDto>>(
            "/api/documents?page=1&pageSize=2");
        var second = await _fixture.Client.GetFromJsonAsync<PagedResponse<DocumentListItemDto>>(
            "/api/documents?page=2&pageSize=2");

        Assert.Equal(3, first!.Total);
        Assert.Equal(3, second!.Total);
        Assert.Equal(2, first.Items.Count);
        Assert.Single(second.Items);
        Assert.Equal(3, first.Items.Concat(second.Items).Select(item => item.Id).Distinct().Count());
        var queries = _fixture.SqlStatements.ToArray();
        Assert.NotEmpty(queries);
        Assert.All(queries, sql => Assert.DoesNotContain("\"Content\"", sql));
        Assert.Contains(queries, sql => sql.Contains("LIMIT") && sql.Contains("OFFSET"));
    }

    [Theory]
    [InlineData("country=INVALID")]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=21474838&pageSize=100")]
    public async Task InvalidFilter_ReturnsErrorResponse(string query)
    {
        var response = await _fixture.Client.GetAsync($"/api/documents?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(400, json.RootElement.GetProperty("statusCode").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("message").GetString()));
    }

    [Fact]
    public async Task InvalidFilter_WithUnsupportedAcceptHeader_StillReturnsValidationError()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/documents?page=0");
        request.Headers.Accept.ParseAdd("text/plain");
        var response = await _fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(400, json.RootElement.GetProperty("statusCode").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("message").GetString()));
    }
}
