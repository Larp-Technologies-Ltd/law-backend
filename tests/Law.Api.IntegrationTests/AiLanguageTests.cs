using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Law.Api.Contracts;
using Law.Application.AIGateway;
using Law.Application.Library;
using Law.Domain.Entities;
using Law.Infrastructure.AI;

namespace Law.Api.IntegrationTests;

[CollectionDefinition(nameof(AiLanguageTests), DisableParallelization = true)]
public sealed class AiLanguageCollection;

[Collection(nameof(AiLanguageTests))]
public sealed class AiLanguageTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Theory]
    [InlineData("uk-UA", "en-US", "Тестова відповідь")]
    [InlineData(null, "fr", "Test answer")]
    [InlineData(null, "de;q=1, en-GB;q=0.9, ru;q=0.5", "Test answer")]
    [InlineData(null, "en;q=0, ru-RU;q=0.5", "Заглушка AIGateway")]
    public async Task Ask_PrefersInterfaceLanguageAndPreservesSourceText(
        string? language, string header, string expectedPrefix)
    {
        await fixture.ResetDatabaseAsync();
        const string excerpt = "Публічний реєстр містить доступні відомості.";
        var document = LegalDocument.Create("Реєстр", Country.Create("Україна", "UA"),
            Topic.Create("Реєстри"), "law", content: excerpt);
        await fixture.SeedAsync(db =>
        {
            db.LegalDocuments.Add(document);
            return Task.CompletedTask;
        });

        using var request = CreateRequest(language, header, "реєстр");
        using var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var answer = await response.Content.ReadFromJsonAsync<AiAskResponse>();
        Assert.NotNull(answer);
        Assert.StartsWith(expectedPrefix, Assert.Single(answer.Choices).Message.Content);
        Assert.Equal(excerpt, Assert.Single(answer.Sources).Excerpt);
        Assert.Equal("наша база", answer.Sources[0].SourceType);
    }

    [Fact]
    public async Task Ask_RejectsUnsupportedExplicitLanguageAndLocalizesNoMatch()
    {
        await fixture.ResetDatabaseAsync();
        using var invalid = CreateRequest("de", "en", "question");
        using var badRequest = await fixture.Client.SendAsync(invalid);
        Assert.Equal(HttpStatusCode.BadRequest, badRequest.StatusCode);

        using var missing = CreateRequest("en", "ru", "question");
        using var noMatch = await fixture.Client.SendAsync(missing);
        Assert.Equal(HttpStatusCode.NotFound, noMatch.StatusCode);
        var error = await noMatch.Content.ReadFromJsonAsync<ApiError>();
        Assert.StartsWith("No documents", error!.Message);
    }

    [Fact]
    public async Task Nvidia_ReceivesServerSideLanguagePreferenceAndUntranslatedQuote()
    {
        var document = LegalDocument.Create("Law", Country.Create("Україна", "UA"),
            Topic.Create("Topic"), "law");
        const string excerpt = "Усі люди є вільні і рівні.";
        var evidence = new { documentId = document.Id, quote = excerpt };
        var result = JsonSerializer.Serialize(new
        {
            claims = new[] { new { text = "People are free and equal.", evidence = new[] { evidence } } }
        });
        var payload = JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = result } } } });
        var handler = new NvidiaGatewayTests.RecordingHandler(HttpStatusCode.OK, payload);
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://example.com/v1/") };
        var gateway = new NvidiaAIGateway(client, "test-key");

        var answer = await gateway.GenerateAsync(
            AIRequest.Create([new AIMessage("user", "Question")], interfaceLanguage: "en-GB"),
            [new RetrievedSource(document, excerpt)]);

        using var sent = JsonDocument.Parse(handler.Body);
        var messages = sent.RootElement.GetProperty("messages");
        Assert.Contains("на английском", messages[0].GetProperty("content").GetString());
        Assert.Contains(excerpt, messages[1].GetProperty("content").GetString());
        Assert.Equal(excerpt, Assert.Single(answer.Answer!.Citations).Excerpt);
    }

    private static HttpRequestMessage CreateRequest(string? language, string header, string question)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/ai/ask")
        {
            Content = JsonContent.Create(new
            {
                interfaceLanguage = language,
                country = "UA",
                messages = new[] { new { role = "user", content = question } }
            })
        };
        request.Headers.TryAddWithoutValidation("Accept-Language", header);
        return request;
    }
}
