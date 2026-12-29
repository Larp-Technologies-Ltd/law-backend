using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Law.Domain.Entities;

namespace Law.Api.IntegrationTests;

// Explicitly opt in: these tests make paid network requests using a configured NVIDIA key.
public sealed class NvidiaLiveTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Theory]
    [InlineData("qwen/qwen4-35b-a3b")]
    [InlineData("nvidia/nemotron-3.5-decision-8b")]
    [InlineData("thinkingmachines/inkling-2-mini")]
    public async Task Backend_CanRequestModel(string model)
    {
        if (Environment.GetEnvironmentVariable("LAW_TEST_NVIDIA_LIVE") != "1")
            return;

        await fixture.ResetDatabaseAsync();
        var document = LegalDocument.Create("Test law", Country.Create("Ukraine", "UA"),
            Topic.Create("Test topic"), "Test", content: "Article 1: The test fee is ten hryvnias.");
        await fixture.SeedAsync(db =>
        {
            db.Add(document);
            return Task.CompletedTask;
        });

        var response = await fixture.Client.PostAsJsonAsync("/api/ai/ask", new
        {
            model,
            country = "UA",
            messages = new[] { new { role = "user", content = "What is the test fee?" } }
        });
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Model {model}: backend returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("provider", json.RootElement.GetProperty("usage").GetProperty("source").GetString());
        var sources = json.RootElement.GetProperty("sources").EnumerateArray()
            .ToDictionary(source => source.GetProperty("citationId").GetGuid());
        var claims = json.RootElement.GetProperty("claims").EnumerateArray().ToArray();
        Assert.NotEmpty(claims);
        Assert.All(claims, claim =>
        {
            foreach (var id in claim.GetProperty("citationIds").EnumerateArray())
            {
                var source = sources[id.GetGuid()];
                Assert.Equal(document.Id, source.GetProperty("documentId").GetGuid());
                Assert.Contains(source.GetProperty("excerpt").GetString()!, document.Content!);
            }
        });
    }
}
