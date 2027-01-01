using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Law.Domain.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Law.Api.IntegrationTests;

public sealed class NvidiaAskEndpointTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    private const string Question = "How many hryvnias is the test fee?";
    private const string Quote = "The test fee is 10 hryvnias.";
    private const string Answer = "It costs 10 hryvnias.";

    [Theory]
    [InlineData("stop", HttpStatusCode.OK)]
    [InlineData("content_filter", HttpStatusCode.BadGateway)]
    public async Task Ask_OnlyReturnsVerifiedAnswerForCompletedGeneration(string reason, HttpStatusCode expected)
    {
        await fixture.ResetDatabaseAsync();
        var document = LegalDocument.Create("Test law", Country.Create("Ukraine", "UA"),
            Topic.Create("Fees"), "Test", content: $"Article 1: {Quote}");
        await fixture.SeedAsync(db =>
        {
            db.Add(document);
            return Task.CompletedTask;
        });

        var handler = new NvidiaHandler(document.Id, reason);
        using var transport = new HttpClient(handler) { BaseAddress = new Uri("https://nvidia.invalid/v1/") };
        await using var factory = fixture.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("AI:Provider", "nvidia");
            builder.UseSetting("AI:Nvidia:ApiKey", "test-key");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<HttpClient>();
                services.AddSingleton(transport);
            });
        });
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/ai/ask", new
        {
            country = "UA",
            model = "nvidia/nemotron-3.5-lightning-30b-a3b",
            interfaceLanguage = "en",
            messages = new[] { new { role = "user", content = Question } }
        });

        var request = Assert.Single(handler.Requests);
        Assert.False(request.GetProperty("chat_template_kwargs").GetProperty("enable_thinking").GetBoolean());
        var messages = request.GetProperty("messages").EnumerateArray().ToArray();
        Assert.Equal("user", messages[^1].GetProperty("role").GetString());
        Assert.Equal(Question, messages[^1].GetProperty("content").GetString());
        Assert.Contains(messages, message => message.GetProperty("content").GetString()!.Contains(Quote));
        Assert.Equal(expected, response.StatusCode);
        if (expected != HttpStatusCode.OK)
            return;

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var source = Assert.Single(body.GetProperty("sources").EnumerateArray());
        Assert.Equal(document.Id, source.GetProperty("documentId").GetGuid());
        Assert.Equal(Quote, source.GetProperty("excerpt").GetString());
        var claim = Assert.Single(body.GetProperty("claims").EnumerateArray());
        Assert.Equal(Answer, claim.GetProperty("text").GetString());
        Assert.Equal(source.GetProperty("citationId").GetGuid(),
            Assert.Single(claim.GetProperty("citationIds").EnumerateArray()).GetGuid());
        var usage = body.GetProperty("usage");
        Assert.Equal("provider", usage.GetProperty("source").GetString());
        Assert.Equal(21, usage.GetProperty("promptTokens").GetInt32());
        Assert.Equal(7, usage.GetProperty("completionTokens").GetInt32());
        Assert.Equal(28, usage.GetProperty("totalTokens").GetInt32());
    }

    private sealed class NvidiaHandler(Guid documentId, string reason) : HttpMessageHandler
    {
        public List<JsonElement> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken));
            var content = JsonSerializer.Serialize(new
            {
                claims = new[] { new { text = Answer, evidence = new[] { new { documentId, quote = Quote } } } }
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    choices = new[] { new { finish_reason = reason, message = new { content } } },
                    usage = new { prompt_tokens = 21, completion_tokens = 7, total_tokens = 28 }
                })
            };
        }
    }
}
