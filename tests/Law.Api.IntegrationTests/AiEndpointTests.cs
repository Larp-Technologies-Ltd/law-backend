using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Law.Domain.Entities;

namespace Law.Api.IntegrationTests;

public sealed class AiEndpointTests : IClassFixture<LawApiFixture>
{
    private readonly LawApiFixture _fixture;

    public AiEndpointTests(LawApiFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Ask_ReturnsOpenAiCompatibleAnswerWithSources_WhenDocumentsExist()
    {
        await _fixture.ResetDatabaseAsync();

        var country = Country.Create("Russia", "RU");
        var topic = Topic.Create("Civil law");
        var document = LegalDocument.Create(
            "Civil Code",
            country,
            topic,
            "Code",
            "Civil legislation description",
            "Article 1. Civil legislation is based on equality of participants.",
            adoptedAt: new DateOnly(1994, 11, 30));

        await _fixture.SeedAsync(db =>
        {
            db.Add(document);
            return Task.CompletedTask;
        });

        var request = new
        {
            model = "test-model",
            messages = new[] { new { role = "user", content = "What is civil legislation?" } },
            country = "RU",
            topic = topic.Id
        };

        var response = await _fixture.Client.PostAsJsonAsync("/api/ai/ask", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;

        Assert.StartsWith("chatcmpl-stub-", root.GetProperty("id").GetString());
        Assert.Equal("chat.completion", root.GetProperty("object").GetString());
        Assert.Equal("test-model", root.GetProperty("model").GetString());
        Assert.True(root.GetProperty("created").GetInt64() > 0);
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("disclaimer").GetString()));
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"), root.GetProperty("date").GetString());

        var choice = root.GetProperty("choices")[0];
        Assert.Equal("assistant", choice.GetProperty("message").GetProperty("role").GetString());
        Assert.Contains("Civil Code", choice.GetProperty("message").GetProperty("content").GetString());
        Assert.Equal("stop", choice.GetProperty("finish_reason").GetString());
        Assert.False(choice.TryGetProperty("finishReason", out _));

        var usage = root.GetProperty("usage");
        Assert.True(usage.GetProperty("promptTokens").GetInt32() > 0);
        Assert.True(usage.GetProperty("completionTokens").GetInt32() > 0);
        Assert.Equal(
            usage.GetProperty("promptTokens").GetInt32() + usage.GetProperty("completionTokens").GetInt32(),
            usage.GetProperty("totalTokens").GetInt32());

        var source = root.GetProperty("sources")[0];
        Assert.Equal(document.Id, source.GetProperty("documentId").GetGuid());
        Assert.Equal("Civil Code", source.GetProperty("documentTitle").GetString());
        Assert.Equal("наша база", source.GetProperty("sourceType").GetString());
        Assert.Equal("1994-11-30", source.GetProperty("date").GetString());
        Assert.Contains("Article 1", source.GetProperty("excerpt").GetString());
    }

    [Fact]
    public async Task Ask_ReturnsNotFound_WhenNoSourcesMatchFilters()
    {
        await _fixture.ResetDatabaseAsync();

        var country = Country.Create("Russia", "RU");
        var topic = Topic.Create("Civil law");
        var document = LegalDocument.Create("Civil Code", country, topic, "Code", content: "Content");

        await _fixture.SeedAsync(db =>
        {
            db.Add(document);
            return Task.CompletedTask;
        });

        var request = new
        {
            messages = new[] { new { role = "user", content = "Question" } },
            country = "BY"
        };

        var response = await _fixture.Client.PostAsJsonAsync("/api/ai/ask", request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Ask_ReturnsBadRequest_ForInvalidRequest()
    {
        var emptyMessages = new
        {
            messages = Array.Empty<object>()
        };

        var emptyResponse = await _fixture.Client.PostAsJsonAsync("/api/ai/ask", emptyMessages);
        Assert.Equal(HttpStatusCode.BadRequest, emptyResponse.StatusCode);

        var invalidCountry = new
        {
            messages = new[] { new { role = "user", content = "Question" } },
            country = "INVALID"
        };

        var invalidCountryResponse = await _fixture.Client.PostAsJsonAsync("/api/ai/ask", invalidCountry);
        Assert.Equal(HttpStatusCode.BadRequest, invalidCountryResponse.StatusCode);

        var nullMessage = new
        {
            messages = new object?[] { null }
        };

        var nullMessageResponse = await _fixture.Client.PostAsJsonAsync("/api/ai/ask", nullMessage);
        Assert.Equal(HttpStatusCode.BadRequest, nullMessageResponse.StatusCode);

        var noUserMessage = new
        {
            messages = new[] { new { role = "assistant", content = "Question" } }
        };

        var noUserMessageResponse = await _fixture.Client.PostAsJsonAsync("/api/ai/ask", noUserMessage);
        Assert.Equal(HttpStatusCode.BadRequest, noUserMessageResponse.StatusCode);

        var blankContent = new
        {
            messages = new[] { new { role = "user", content = "   " } }
        };

        var blankContentResponse = await _fixture.Client.PostAsJsonAsync("/api/ai/ask", blankContent);
        Assert.Equal(HttpStatusCode.BadRequest, blankContentResponse.StatusCode);
    }

    [Fact]
    public async Task Ask_AppliesBothFilters_LimitsSources_AndTruncatesExcerpts()
    {
        await _fixture.ResetDatabaseAsync();
        var country = Country.Create("Russia", "RU");
        var otherCountry = Country.Create("Belarus", "BY");
        var topic = Topic.Create("Civil law");
        var otherTopic = Topic.Create("Criminal law");
        var matches = Enumerable.Range(1, 7)
            .Select(index => LegalDocument.Create(
                $"Matching {index}", country, topic, "Code", content: new string('x', 4096)))
            .ToArray();
        await _fixture.SeedAsync(db =>
        {
            db.AddRange(matches);
            for (var index = 0; index < matches.Length; index++)
                db.Entry(matches[index]).Property(document => document.CreatedAtUtc).CurrentValue =
                    DateTimeOffset.UnixEpoch.AddDays(index);
            db.Add(LegalDocument.Create("Wrong country", otherCountry, topic, "Code"));
            db.Add(LegalDocument.Create("Wrong topic", country, otherTopic, "Code"));
            return Task.CompletedTask;
        });

        var request = new
        {
            messages = new[] { new { role = " USER ", content = "Question" } },
            country = " ru ",
            topic = topic.Id
        };
        var response = await _fixture.Client.PostAsJsonAsync("/api/ai/ask", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var sources = json.RootElement.GetProperty("sources").EnumerateArray().ToArray();

        Assert.Equal("stub", json.RootElement.GetProperty("model").GetString());
        Assert.Equal(5, sources.Length);
        Assert.All(sources, source =>
        {
            Assert.Contains(matches, document => document.Id == source.GetProperty("documentId").GetGuid());
            Assert.Equal(2048, source.GetProperty("excerpt").GetString()!.Length);
        });
        var expected = matches.OrderByDescending(document => document.CreatedAtUtc).ThenBy(document => document.Id)
            .Take(5).Select(document => document.Id);
        Assert.Equal(expected, sources.Select(source => source.GetProperty("documentId").GetGuid()));
    }

    [Fact]
    public async Task Ask_UsesDescriptionOrTitle_WhenContentIsMissing()
    {
        await _fixture.ResetDatabaseAsync();
        var country = Country.Create("Russia", "RU");
        var topic = Topic.Create("Civil law");
        var withDescription = LegalDocument.Create("First", country, topic, "Code", description: "Description");
        var titleOnly = LegalDocument.Create("Second", country, topic, "Code");
        await _fixture.SeedAsync(db =>
        {
            db.AddRange(withDescription, titleOnly);
            return Task.CompletedTask;
        });

        var response = await _fixture.Client.PostAsJsonAsync("/api/ai/ask", new
        {
            messages = new[] { new { role = "user", content = "Question" } }
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var excerpts = json.RootElement.GetProperty("sources").EnumerateArray()
            .ToDictionary(source => source.GetProperty("documentId").GetGuid(), source => source.GetProperty("excerpt").GetString());

        Assert.Equal("Description", excerpts[withDescription.Id]);
        Assert.Equal("Second", excerpts[titleOnly.Id]);
    }
}
