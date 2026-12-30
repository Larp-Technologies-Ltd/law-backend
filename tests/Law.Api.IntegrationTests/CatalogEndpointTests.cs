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
        var expected = Assert.Throws<RequestValidationException>(() => DocumentFilter.Create(country, null));

        using var response = await fixture.Client.GetAsync($"/api/topics?country={Uri.EscapeDataString(country)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(new ApiError(expected.Message, 400), await response.Content.ReadFromJsonAsync<ApiError>());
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
}
