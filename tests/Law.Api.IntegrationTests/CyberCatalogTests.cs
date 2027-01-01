using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Law.Api.IntegrationTests;

public sealed class CyberCatalogTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Fact]
    public async Task Countries_ReturnSupportedCountriesInOrder()
    {
        using var response = await fixture.Client.GetAsync("/api/cyber/countries");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var countries = json.RootElement.EnumerateArray().ToArray();
        Assert.Equal(["DE", "PL", "UA", "US"], countries.Select(x => x.GetProperty("code").GetString()));
        Assert.All(countries, x =>
        {
            Assert.False(string.IsNullOrWhiteSpace(x.GetProperty("name").GetString()));
        });
    }

    [Fact]
    public async Task Comparison_HasOrderedRowsAndSecureSources()
    {
        using var response = await fixture.Client.GetAsync("/api/cyber/comparison?first=de&second=us&language=en");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal("DE", root.GetProperty("first").GetProperty("code").GetString());
        Assert.Equal("US", root.GetProperty("second").GetProperty("code").GetString());
        var rows = root.GetProperty("rows").EnumerateArray().ToArray();
        Assert.Equal(["cybersecurity", "data", "incidents", "infrastructure", "liability"],
            rows.Select(x => x.GetProperty("id").GetString()));
        Assert.All(rows, row =>
        {
            foreach (var side in new[] { "first", "second" })
            {
                var item = row.GetProperty(side);
                Assert.NotEmpty(item.GetProperty("title").GetString()!);
                Assert.NotEmpty(item.GetProperty("sourceReference").GetString()!);
                Assert.Equal(Uri.UriSchemeHttps, new Uri(item.GetProperty("sourceUrl").GetString()!).Scheme);
                Assert.NotEmpty(item.GetProperty("summary").GetString()!);
            }
        });
    }

    [Theory]
    [InlineData("")]
    [InlineData("?first=DE")]
    [InlineData("?second=US")]
    [InlineData("?first=DE&second=DE")]
    [InlineData("?first=ZZ&second=US")]
    [InlineData("?first=DE&second=ZZ")]
    [InlineData("?first=DE&second=US&language=fr")]
    public async Task Comparison_InvalidInputs_ReturnBadRequest(string query)
    {
        using var response = await fixture.Client.GetAsync("/api/cyber/comparison" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("uk")]
    [InlineData("ru")]
    public async Task Comparison_AcceptsSupportedLanguages(string language)
    {
        using var response = await fixture.Client.GetAsync($"/api/cyber/comparison?first=DE&second=US&language={language}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Materials_ReturnTwentyByDefaultAndFiveForCountry()
    {
        var all = await fixture.Client.GetFromJsonAsync<JsonElement[]>("/api/cyber/materials");
        Assert.NotNull(all);
        Assert.Equal(20, all.Length);
        Assert.All(all, ValidateMaterial);
        var ids = all.Select(item => $"{item.GetProperty("country").GetString()}:{item.GetProperty("area").GetString()}").ToArray();
        Assert.Equal(20, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains("UA:data", ids);
        Assert.All(all, item => Assert.Contains(item.GetProperty("type").GetString(), new[] { "law", "regulation", "other" }));

        var ukraine = await fixture.Client.GetFromJsonAsync<JsonElement[]>("/api/cyber/materials?country=UA");
        Assert.NotNull(ukraine);
        Assert.Equal(5, ukraine.Length);
        Assert.All(ukraine, item => Assert.Equal("UA", item.GetProperty("country").GetString()));
    }

    [Fact]
    public async Task Materials_FiltersByAreaAndQuery()
    {
        var data = await fixture.Client.GetFromJsonAsync<JsonElement[]>("/api/cyber/materials?country=UA&area=data");
        Assert.NotNull(data);
        Assert.NotEmpty(data);
        Assert.All(data, item =>
        {
            Assert.Equal("UA", item.GetProperty("country").GetString());
            Assert.Equal("data", item.GetProperty("area").GetString());
        });

        var filtered = await fixture.Client.GetFromJsonAsync<JsonElement[]>("/api/cyber/materials?country=UA&area=data&q=unlikely-no-match-123");
        Assert.NotNull(filtered);
        Assert.Empty(filtered);
    }

    [Theory]
    [InlineData("?area=unknown")]
    [InlineData("?country=ZZ")]
    [InlineData("?language=pl")]
    public async Task Materials_InvalidFilters_ReturnBadRequest(string query)
    {
        using var response = await fixture.Client.GetAsync("/api/cyber/materials" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Materials_FilterByTypeAndCountryAreaAndFindPrivacy()
    {
        var regulations = await fixture.Client.GetFromJsonAsync<JsonElement[]>("/api/cyber/materials?type=regulation");
        Assert.NotNull(regulations);
        Assert.NotEmpty(regulations);
        Assert.All(regulations, item => Assert.Equal("regulation", item.GetProperty("type").GetString()));

        var incidents = await fixture.Client.GetFromJsonAsync<JsonElement[]>("/api/cyber/materials?country=UA&area=incidents");
        Assert.NotNull(incidents);
        Assert.NotEmpty(incidents);
        Assert.All(incidents, item =>
        {
            Assert.Equal("UA", item.GetProperty("country").GetString());
            Assert.Equal("incidents", item.GetProperty("area").GetString());
        });

        var privacy = await fixture.Client.GetFromJsonAsync<JsonElement[]>("/api/cyber/materials?country=US&q=privacy");
        Assert.NotNull(privacy);
        Assert.NotEmpty(privacy);
        Assert.All(privacy, item => Assert.Equal("US", item.GetProperty("country").GetString()));
    }

    [Fact]
    public async Task Comparison_LanguageParameterOverridesAcceptLanguage()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/cyber/comparison?first=DE&second=US&language=uk");
        request.Headers.TryAddWithoutValidation("Accept-Language", "ru");
        using var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Contains("Нім", json.RootElement.GetProperty("first").GetProperty("name").GetString(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("uk", "Нім")]
    [InlineData("ru", "Гер")]
    public async Task Comparison_AcceptLanguageLocalizesWithoutParameter(string language, string expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/cyber/comparison?first=DE&second=US");
        request.Headers.TryAddWithoutValidation("Accept-Language", language);
        using var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Contains(expected, json.RootElement.GetProperty("first").GetProperty("name").GetString(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Materials_QueryLongerThan256Characters_ReturnsBadRequest()
    {
        using var response = await fixture.Client.GetAsync("/api/cyber/materials?q=" + new string('a', 257));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Translations_KeepOriginalTitlesAndSources()
    {
        var original = await fixture.Client.GetFromJsonAsync<JsonElement[]>("/api/cyber/materials");
        Assert.NotNull(original);
        foreach (var language in new[] { "uk", "ru" })
        {
            var translated = await fixture.Client.GetFromJsonAsync<JsonElement[]>($"/api/cyber/materials?language={language}");
            Assert.NotNull(translated);
            Assert.Equal(original.Length, translated.Length);
            foreach (var (source, item) in original.Zip(translated))
            {
                foreach (var field in new[] { "id", "originalTitle", "sourceUrl", "sourceReference" })
                    Assert.Equal(source.GetProperty(field).GetString(), item.GetProperty(field).GetString());
                foreach (var field in new[] { "title", "summary", "areaName" })
                    Assert.NotEqual(source.GetProperty(field).GetString(), item.GetProperty(field).GetString());
            }
        }
    }

    private static void ValidateMaterial(JsonElement item)
    {
        Assert.NotEmpty(item.GetProperty("country").GetString()!);
        Assert.NotEmpty(item.GetProperty("area").GetString()!);
        Assert.NotEmpty(item.GetProperty("title").GetString()!);
        Assert.NotEmpty(item.GetProperty("sourceReference").GetString()!);
        Assert.Equal(Uri.UriSchemeHttps, new Uri(item.GetProperty("sourceUrl").GetString()!).Scheme);
        Assert.NotEmpty(item.GetProperty("summary").GetString()!);
    }
}
