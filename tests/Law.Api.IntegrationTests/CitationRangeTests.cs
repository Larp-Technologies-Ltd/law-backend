using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Law.Application.AIGateway;
using Law.Domain.Entities;
using Law.Infrastructure.AI;
using Law.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Law.Api.IntegrationTests;

[CollectionDefinition(nameof(CitationRangeTests), DisableParallelization = true)]
public sealed class CitationRangeCollection;

[Collection(nameof(CitationRangeTests))]
public sealed class CitationRangeTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    private const string TestAccessKey = "citation-range-tests-local-access-key";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ask_UsesSelectedFragmentForQuoteAndRange(bool quoteIsInSelectedFragment)
    {
        await fixture.ResetDatabaseAsync();

        const int fragmentStride = 1600;
        const string quote = "The register 🗂️ lists  two entries.\r\nThe notice remains public.";
        const string firstFragmentOnly = "The former schedule is void.";
        const string leadIn = "\r\n  🧪 ";
        var opening = $"{firstFragmentOnly}\n{quote}\n🧭📚 ";
        var prefix = opening + new string('x', fragmentStride - opening.EnumerateRunes().Count());
        // The sole search term is past even the 1800-character end of the first fragment.
        // The second copy of the quote is in the selected fragment, not at its start.
        var content = prefix + leadIn + quote + "\r\n" + new string('y', 250) + " lacustrinepermit.";
        var document = LegalDocument.Create("Synthetic register", Country.Create("United States", "US"),
            Topic.Create("Registers"), "Test law", content: content);
        await fixture.SeedAsync(db =>
        {
            db.Add(document);
            return Task.CompletedTask;
        });
        await VersionDocumentAsync(document);

        var reply = JsonSerializer.Serialize(new
        {
            claims = new[]
            {
                new
                {
                    text = "Synthetic answer",
                    evidence = new[] { new { documentId = document.Id, quote = quoteIsInSelectedFragment ? quote : firstFragmentOnly } }
                }
            }
        });
        var body = JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = reply } } } });
        var handler = new NvidiaGatewayTests.RecordingHandler(HttpStatusCode.OK, body);
        using var providerClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://provider.invalid/v1/")
        };
        using var factory = CreateFactory(new NvidiaAIGateway(providerClient, "local-test-key"));
        using var client = CreateClient(factory);
        using var response = await AskAsync(client, "US", "What is lacustrinepermit?");

        if (!quoteIsInSelectedFragment)
        {
            // A verbatim match elsewhere in the full Content must not legitimize the quote.
            Assert.NotEmpty(handler.Body);
            await AssertErrorAsync(response, HttpStatusCode.BadGateway);
            return;
        }

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var answer = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var source = Assert.Single(answer.RootElement.GetProperty("sources").EnumerateArray());
        Assert.Equal(document.Id, source.GetProperty("documentId").GetGuid());
        var returnedContent = await ReadDocumentContentAsync(client, source, "US");
        Assert.Equal(content, returnedContent);
        Assert.Equal(firstFragmentOnly.Length + 1, returnedContent.IndexOf(quote, StringComparison.Ordinal));
        AssertRange(source, returnedContent, prefix.Length + leadIn.Length, quote);
    }

    [Theory]
    [InlineData("UA", "uk", "Україна", "Який реєстр в Україні?", "Реєстр відкритий.", "Which notice is required?")]
    [InlineData("US", "en", "United States", "Which notice is required?", "A notice is required.", "Jaki termin w Polsce?")]
    [InlineData("PL", "pl", "Polska", "Jaki termin w Polsce?", "Termin wynosi siedem dni.", "Hvilken klagefrist har Norge?")]
    [InlineData("NO", "nb", "Norge", "Hvilken klagefrist har Norge?", "Klagefrist er tre uker.", "Який реєстр в Україні?")]
    public async Task Ask_ReturnsLocalSourceOrNotFound_WhenOnlyAnotherCountryHasTheRule(
        string country, string language, string countryName, string question, string rule, string foreignQuestion)
    {
        await fixture.ResetDatabaseAsync();

        var topic = Topic.Create("Synthetic rules");
        var expected = LegalDocument.Create($"Synthetic rule ({language})",
            Country.Create(countryName, country, officialLanguage: language), topic, "Test law", content: rule);
        // Seed a competing hit for the positive question and all rules absent from the selected scope.
        var foreign = LegalDocument.Create("Out-of-scope rules", Country.Create("Canada", "CA"), topic, "Test law",
            content: $"{rule}\nРеєстр відкритий.\nA notice is required.\nTermin wynosi siedem dni.\nKlagefrist er tre uker.");
        await fixture.SeedAsync(db =>
        {
            db.AddRange(expected, foreign);
            return Task.CompletedTask;
        });
        await VersionDocumentAsync(expected);

        using var factory = CreateFactory(new StubAIGateway());
        using var client = CreateClient(factory);
        using var response = await AskAsync(client, country, question);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var answer = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var source = Assert.Single(answer.RootElement.GetProperty("sources").EnumerateArray());
        Assert.Equal(expected.Id, source.GetProperty("documentId").GetGuid());
        var returnedContent = await ReadDocumentContentAsync(client, source, country, language);
        Assert.Equal(rule, returnedContent);
        AssertRange(source, returnedContent, 0, rule);

        using var missing = await AskAsync(client, country, foreignQuestion);
        await AssertErrorAsync(missing, HttpStatusCode.NotFound);

        using var foundAbroad = await AskAsync(client, "CA", foreignQuestion);
        Assert.Equal(HttpStatusCode.OK, foundAbroad.StatusCode);
        using var abroad = JsonDocument.Parse(await foundAbroad.Content.ReadAsStringAsync());
        var foreignSource = Assert.Single(abroad.RootElement.GetProperty("sources").EnumerateArray());
        Assert.Equal(foreign.Id, foreignSource.GetProperty("documentId").GetGuid());
        Assert.False(foreignSource.TryGetProperty("textRange", out _));
    }

    [Fact]
    public async Task Ask_ProviderUnavailable_ReturnsBadGatewayWithoutSources()
    {
        await fixture.ResetDatabaseAsync();
        var document = LegalDocument.Create("Synthetic notice",
            Country.Create("United States", "US"), Topic.Create("Notices"),
            "Test law", content: "A permit notice is required.");
        await fixture.SeedAsync(db =>
        {
            db.Add(document);
            return Task.CompletedTask;
        });

        var handler = new NvidiaGatewayTests.RecordingHandler(HttpStatusCode.ServiceUnavailable, "");
        using var providerClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://provider.invalid/v1/")
        };
        using var factory = CreateFactory(new NvidiaAIGateway(providerClient, "local-test-key"));
        using var client = CreateClient(factory);
        using var response = await AskAsync(client, "US", "Which permit notice is required?");

        Assert.NotEmpty(handler.Body);
        await AssertErrorAsync(response, HttpStatusCode.BadGateway);
    }

    private WebApplicationFactory<Program> CreateFactory(IAIGateway gateway)
    {
        using var scope = fixture.Services.CreateScope();
        var connectionString = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString()!;
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
            builder.UseSetting("Database:AutoMigrate", "false");
            builder.UseSetting("AI:Provider", "stub");
            builder.UseSetting("AI:AccessKey", TestAccessKey);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAIGateway>();
                services.AddSingleton(gateway);
            });
        });
    }

    private Task VersionDocumentAsync(LegalDocument document) => fixture.SeedAsync(db =>
        db.Database.ExecuteSqlAsync($"""
            UPDATE "LegalDocuments"
            SET "ActId" = {document.Id}, "PublicationUrl" = 'https://example.org/test-edition',
                "ContentSha256" = encode(sha256(convert_to("Content", 'UTF8')), 'hex')
            WHERE "Id" = {document.Id};
            """));

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-API-Key", TestAccessKey);
        return client;
    }

    private static Task<HttpResponseMessage> AskAsync(HttpClient client, string country, string question) =>
        client.PostAsJsonAsync("/api/ai/ask", new
        {
            country,
            messages = new[] { new { role = "user", content = question } }
        });

    private static async Task<string> ReadDocumentContentAsync(
        HttpClient client, JsonElement source, string country, string? language = null)
    {
        var documentId = source.GetProperty("documentId").GetGuid();
        using var response = await client.GetAsync($"/api/documents/{documentId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var details = document.RootElement;
        Assert.Equal(documentId, details.GetProperty("id").GetGuid());
        var documentCountry = details.GetProperty("country");
        Assert.Equal(country, documentCountry.GetProperty("code").GetString());
        if (language is not null)
            Assert.Equal(language, documentCountry.GetProperty("officialLanguage").GetString());
        return details.GetProperty("content").GetString()!;
    }

    private static void AssertRange(JsonElement source, string content, int expectedStart, string expectedQuote)
    {
        var excerpt = source.GetProperty("excerpt").GetString();
        Assert.Equal(expectedQuote, excerpt);
        var range = source.GetProperty("textRange");
        var start = range.GetProperty("start").GetInt32();
        var length = range.GetProperty("length").GetInt32();
        Assert.Equal(expectedStart, start);
        Assert.Equal(expectedQuote.Length, length);
        Assert.Equal(excerpt, content.Substring(start, length));
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)status, error.RootElement.GetProperty("statusCode").GetInt32());
        Assert.False(error.RootElement.TryGetProperty("sources", out _));
    }
}
