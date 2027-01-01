using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Law.Domain.Entities;

namespace Law.Api.IntegrationTests;

// Explicitly opt in: these tests make paid network requests using a configured NVIDIA key.
public sealed class NvidiaLiveTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    private sealed class LiveTheoryAttribute : TheoryAttribute
    {
        public LiveTheoryAttribute()
        {
            if (Environment.GetEnvironmentVariable("LAW_TEST_NVIDIA_LIVE") != "1")
                Skip = "Set LAW_TEST_NVIDIA_LIVE=1 to enable paid NVIDIA requests.";
        }
    }

    [LiveTheory]
    [InlineData("en", "How many hryvnias is the test fee? Use digits.", "10")]
    [InlineData("uk", "Який тестовий збір (test fee) у гривнях? Вкажи цифрами.", "10")]
    [InlineData("ru", "Какой тестовый сбор (test fee) в гривнах? Укажи цифрами.", "10")]
    public async Task Backend_CitesSyntheticFeeInRequestedLanguage(string language, string question, string expected)
    {
        const string model = "nvidia/nemotron-3.5-lightning-30b-a3b";
        await fixture.ResetDatabaseAsync();
        var document = LegalDocument.Create("Test law", Country.Create("Ukraine", "UA"),
            Topic.Create("Test topic"), "Test", content: "Article 1: The test fee is 10 hryvnias.");
        await fixture.SeedAsync(db =>
        {
            db.Add(document);
            return Task.CompletedTask;
        });

        var response = await fixture.Client.PostAsJsonAsync("/api/ai/ask", new
        {
            model,
            country = "UA",
            interfaceLanguage = language,
            messages = new[] { new { role = "user", content = question } }
        });
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Model {model}: backend returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("provider", json.RootElement.GetProperty("usage").GetProperty("source").GetString());
        var sources = json.RootElement.GetProperty("sources").EnumerateArray()
            .ToDictionary(source => source.GetProperty("citationId").GetGuid());
        var claims = json.RootElement.GetProperty("claims").EnumerateArray().ToArray();
        Assert.NotEmpty(claims);
        Assert.Contains(claims, claim => claim.GetProperty("text").GetString()!.Contains(expected, StringComparison.Ordinal));
        Assert.All(claims, claim =>
        {
            var ids = claim.GetProperty("citationIds").EnumerateArray().ToArray();
            Assert.NotEmpty(ids);
            foreach (var id in ids)
            {
                var source = sources[id.GetGuid()];
                Assert.Equal(document.Id, source.GetProperty("documentId").GetGuid());
                Assert.Contains(source.GetProperty("excerpt").GetString()!, document.Content!);
            }
        });
    }
}
