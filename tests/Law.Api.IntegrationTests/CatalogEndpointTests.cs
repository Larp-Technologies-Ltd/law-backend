using System.Net;
using System.Net.Http.Json;
using Law.Api.Contracts;
using Law.Application.Library;
using Law.Application.Validation;
using Law.Domain.Entities;

namespace Law.Api.IntegrationTests;

public sealed class CatalogEndpointTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Fact]
    public async Task Catalogs_WithoutDocuments_ReturnEmptyArrays()
    {
        await fixture.ResetDatabaseAsync();
        await fixture.SeedAsync(db =>
        {
            db.AddRange(Country.Create("Russia", "RU"), Topic.Create("Civil law"));
            return Task.CompletedTask;
        });

        Assert.Empty((await fixture.Client.GetFromJsonAsync<CountryDto[]>("/api/countries"))!);
        Assert.Empty((await fixture.Client.GetFromJsonAsync<TopicDto[]>("/api/topics"))!);
    }

    [Fact]
    public async Task GetTopics_RussianLocalizesKnownNamesAndSortsByLocalizedNameThenId()
    {
        await fixture.ResetDatabaseAsync();
        var ukraine = Country.Create("Ukraine", "UA");
        var constitutional = Topic.Create("Constitutional law");
        var equivalent = Topic.Create("Конституционное право");
        var information = Topic.Create("Інформаційне право");
        var unknown = Topic.Create("Zebra law");
        await fixture.SeedAsync(db =>
        {
            db.AddRange(
                LegalDocument.Create("Constitution", ukraine, constitutional, "Code"),
                LegalDocument.Create("Another constitution", ukraine, equivalent, "Code"),
                LegalDocument.Create("Information", ukraine, information, "Code"),
                LegalDocument.Create("Unknown", ukraine, unknown, "Code"));
            return Task.CompletedTask;
        });

        using var response = await fixture.Client.GetAsync("/api/topics?country=UA&language=ru");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var topics = await response.Content.ReadFromJsonAsync<TopicDto[]>();
        var ids = new[] { constitutional.Id, equivalent.Id }.Order().ToArray();
        Assert.Equal(new[]
        {
            new TopicDto(unknown.Id, "Zebra law"),
            new TopicDto(information.Id, "Информационное право"),
            new TopicDto(ids[0], "Конституционное право"),
            new TopicDto(ids[1], "Конституционное право")
        }, topics);
    }

    [Fact]
    public async Task GetCountries_ReturnsOnlyDocumentCountriesOnceInCodeOrder()
    {
        await fixture.ResetDatabaseAsync();
        var germany = Country.Create("Germany", "DE", "Deutschland", "🇩🇪", "German");
        var switzerland = Country.Create("Switzerland", "CH");
        var topic = Topic.Create("Civil law");
        await fixture.SeedAsync(db =>
        {
            db.AddRange(
                Country.Create("France", "FR"),
                LegalDocument.Create("German Civil Code", germany, topic, "Code"),
                LegalDocument.Create("German Civil Procedure Code", germany, topic, "Code"),
                LegalDocument.Create("Swiss Civil Code", switzerland, topic, "Code"));
            return Task.CompletedTask;
        });

        fixture.SqlStatements.Clear();
        var countries = await fixture.Client.GetFromJsonAsync<CountryDto[]>("/api/countries");
        Assert.DoesNotContain("\"Content\"", Assert.Single(fixture.SqlStatements));

        Assert.Equal(new[]
        {
            new CountryDto(switzerland.Id, "CH", "Switzerland", null, null, null),
            new CountryDto(germany.Id, "DE", "Germany", "Deutschland", "🇩🇪", "German")
        }, countries);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?country=")]
    [InlineData("?country=%20%20")]
    [InlineData("?country=%20rU%20")]
    [InlineData("?country=ZZ")]
    public async Task GetTopics_ReturnsDistinctDocumentTopicsForNormalizedCountry(string query)
    {
        await fixture.ResetDatabaseAsync();
        var russia = Country.Create("Russia", "RU");
        var belarus = Country.Create("Belarus", "BY");
        var civil = Topic.Create("Civil law");
        var tax = Topic.Create("Tax law");
        var labor = Topic.Create("Labor law");
        await fixture.SeedAsync(db =>
        {
            db.AddRange(
                Topic.Create("Unused"),
                LegalDocument.Create("Tax Code", russia, tax, "Code"),
                LegalDocument.Create("Civil Code", russia, civil, "Code"),
                LegalDocument.Create("Civil Procedure Code", russia, civil, "Code"),
                LegalDocument.Create("Belarusian Civil Code", belarus, civil, "Code"),
                LegalDocument.Create("Labor Code", belarus, labor, "Code"));
            return Task.CompletedTask;
        });
        fixture.SqlStatements.Clear();

        var topics = await fixture.Client.GetFromJsonAsync<TopicDto[]>($"/api/topics{query}");

        var civilDto = new TopicDto(civil.Id, civil.Name);
        var taxDto = new TopicDto(tax.Id, tax.Name);
        TopicDto[] expected = query switch
        {
            "?country=ZZ" => [],
            "?country=%20rU%20" => [civilDto, taxDto],
            _ => [civilDto, new TopicDto(labor.Id, labor.Name), taxDto]
        };
        Assert.Equal(expected, topics);

        // Topic names are unique, so the secondary ordering is observable only in SQL.
        var sql = Assert.Single(fixture.SqlStatements);
        Assert.DoesNotContain("\"Content\"", sql);
        Assert.Matches("""ORDER BY\s+(?:\w+\.)?"Name"(?: ASC)?,\s*(?:\w+\.)?"Id"(?! DESC)""", sql);
    }

    [Theory]
    [InlineData("INVALID")]
    [InlineData("R1")]
    [InlineData("РУ")]
    public async Task GetTopics_InvalidCountry_ReturnsDocumentFilterError(string country)
    {
        await fixture.ResetDatabaseAsync();
        Assert.Throws<RequestValidationException>(() => DocumentFilter.Create(country, null));

        using var response = await fixture.Client.GetAsync($"/api/topics?country={Uri.EscapeDataString(country)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(new ApiError("Country code must contain two Latin letters.", 400), await response.Content.ReadFromJsonAsync<ApiError>());
    }

    [Fact]
    public async Task GetDocuments_AcceptsCountryCodeAndTopicIdFromCatalogs()
    {
        await fixture.ResetDatabaseAsync();
        var russia = Country.Create("Russia", "RU");
        var civil = Topic.Create("Civil law");
        var document = LegalDocument.Create("Civil Code", russia, civil, "Code");
        await fixture.SeedAsync(db =>
        {
            db.AddRange(document,
                LegalDocument.Create("Tax Code", russia, Topic.Create("Tax law"), "Code"),
                LegalDocument.Create("Belarusian Civil Code", Country.Create("Belarus", "BY"), civil, "Code"));
            return Task.CompletedTask;
        });

        var countries = await fixture.Client.GetFromJsonAsync<CountryDto[]>("/api/countries");
        var country = Assert.Single(countries!, item => item.Code == "RU");
        var topics = await fixture.Client.GetFromJsonAsync<TopicDto[]>($"/api/topics?country={country.Code}");
        var topic = Assert.Single(topics!, item => item.Name == civil.Name);
        var page = await fixture.Client.GetFromJsonAsync<PagedResponse<DocumentListItemDto>>(
            $"/api/documents?country={country.Code}&topic={topic.Id}");

        Assert.NotNull(page);
        Assert.Equal(1, page.Total);
        var item = Assert.Single(page.Items);
        Assert.Equal(document.Id, item.Id);
        Assert.Equal(country, item.Country);
        Assert.Equal(topic, item.Topic);
    }

    [Theory]
    [InlineData(null, null, "Ukraine", "Constitutional law")]
    [InlineData("en", null, "Ukraine", "Constitutional law")]
    [InlineData("uk", null, "Україна", "Конституційне право")]
    [InlineData("ru", null, "Украина", "Конституционное право")]
    [InlineData(null, "uk;q=0.8,en;q=0.2", "Україна", "Конституційне право")]
    [InlineData(null, "ru;q=0.9,en;q=0.8", "Украина", "Конституционное право")]
    [InlineData("en", "uk;q=1", "Ukraine", "Constitutional law")]
    public async Task UkraineCatalogAndDocuments_LocalizeUsingQueryThenAcceptLanguage(
        string? language, string? acceptLanguage, string countryName, string topicName)
    {
        await fixture.ResetDatabaseAsync();
        var ukraine = Country.Create("Украина", "UA");
        var topic = Topic.Create("Конституционное право");
        var document = LegalDocument.Create("Constitution", ukraine, topic, "Constitution", content: "Constitution text");
        await fixture.SeedAsync(db =>
        {
            db.AddRange(document, LegalDocument.Create("Other", Country.Create("France", "FR"),
                Topic.Create("Other law"), "Other text"));
            return Task.CompletedTask;
        });

        using var countriesResponse = await SendAsync("/api/countries", language, acceptLanguage);
        Assert.Equal(HttpStatusCode.OK, countriesResponse.StatusCode);
        var countries = await countriesResponse.Content.ReadFromJsonAsync<CountryDto[]>();
        var country = Assert.Single(countries!, c => c.Code == "UA");
        Assert.Equal(new CountryDto(ukraine.Id, "UA", countryName, "Україна", "🇺🇦", "uk"), country);

        using var topicsResponse = await SendAsync("/api/topics?country=UA", language, acceptLanguage);
        Assert.Equal(HttpStatusCode.OK, topicsResponse.StatusCode);
        var topics = await topicsResponse.Content.ReadFromJsonAsync<TopicDto[]>();
        Assert.NotNull(topics);
        Assert.Equal([new TopicDto(topic.Id, topicName)], topics);

        using var pageResponse = await SendAsync($"/api/documents?country=UA&topic={topic.Id}", language, acceptLanguage);
        Assert.Equal(HttpStatusCode.OK, pageResponse.StatusCode);
        var page = await pageResponse.Content.ReadFromJsonAsync<PagedResponse<DocumentListItemDto>>();
        Assert.NotNull(page);
        var item = Assert.Single(page.Items);
        Assert.Equal(document.Id, item.Id);
        Assert.Equal(country, item.Country);
        Assert.Equal(topics![0], item.Topic);
        using var detailResponse = await SendAsync($"/api/documents/{document.Id}", language, acceptLanguage);
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        var detail = await detailResponse.Content.ReadFromJsonAsync<DocumentDetailsDto>();
        Assert.NotNull(detail);
        Assert.Equal("Constitution text", detail.Content);
        Assert.Equal(country, detail.Country);
        Assert.Equal(topics[0], detail.Topic);
    }

    [Fact]
    public async Task CatalogAndDocuments_RejectUnsupportedLanguage()
    {
        await fixture.ResetDatabaseAsync();
        foreach (var path in new[] { "/api/countries?language=fr", "/api/topics?language=fr",
                     "/api/documents?language=fr", $"/api/documents/{Guid.NewGuid()}?language=fr" })
        {
            using var response = await fixture.Client.GetAsync(path);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(string path, string? language, string? acceptLanguage)
    {
        var query = language is null ? path : $"{path}{(path.Contains('?') ? '&' : '?')}language={language}";
        using var request = new HttpRequestMessage(HttpMethod.Get, query);
        if (acceptLanguage is not null)
            request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        return await fixture.Client.SendAsync(request);
    }
}
