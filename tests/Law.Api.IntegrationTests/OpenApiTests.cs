using System.Net.Http.Json;
using System.Text.Json;

namespace Law.Api.IntegrationTests;

public sealed class OpenApiTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Fact]
    public async Task Document_DescribesAgentToolsAndRequiresKeyOnlyForAi()
    {
        var contract = await fixture.Client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var paths = contract.GetProperty("paths");
        (string Path, string OperationId)[] reads =
        [
            ("/api/countries", "ListLawCountries"),
            ("/api/cyber/countries", "ListCyberCountries"),
            ("/api/cyber/materials", "ListCyberMaterials"),
            ("/api/cyber/comparison", "CompareCyberLaws"),
            ("/api/trusted-sources/UA", "ListUkrainianOfficialReferences"),
            ("/api/topics", "ListLawTopics"),
            ("/api/documents", "ListLegalDocuments"),
            ("/api/documents/{id}", "GetLegalDocumentRevision"),
            ("/api/articles", "ListLawArticles"),
            ("/api/articles/{slug}", "GetLawArticle"),
            ("/api/articles/{slug}/evidence", "GetArticleEvidence"),
            ("/api/glossary/scopes", "ListLegalGlossaryScopes"),
            ("/api/glossary", "ListLegalGlossaryTerms"),
            ("/api/glossary/{id}", "GetLegalGlossaryTerm")
        ];
        Assert.False(contract.TryGetProperty("security", out _));
        foreach (var (path, operationId) in reads)
        {
            var read = paths.GetProperty(path).GetProperty("get");
            Assert.Equal(operationId, read.GetProperty("operationId").GetString());
            if (path.StartsWith("/api/cyber/", StringComparison.Ordinal))
                Assert.True(read.GetProperty("responses").GetProperty("200").TryGetProperty("content", out _));
            Assert.False(read.TryGetProperty("security", out _));
        }

        var parameters = paths.GetProperty("/api/glossary").GetProperty("get").GetProperty("parameters");
        foreach (var name in new[] { "country", "language" })
        {
            var parameter = Assert.Single(parameters.EnumerateArray(),
                parameter => parameter.GetProperty("name").GetString() == name);
            Assert.True(parameter.GetProperty("required").GetBoolean());
        }

        var ask = paths.GetProperty("/api/ai/ask").GetProperty("post");
        Assert.Equal("AskLawWithSources", ask.GetProperty("operationId").GetString());
        var security = Assert.Single(ask.GetProperty("security").EnumerateArray());
        Assert.Empty(security.GetProperty("LawAiKey").EnumerateArray());
        var key = contract.GetProperty("components").GetProperty("securitySchemes").GetProperty("LawAiKey");
        Assert.Equal("apiKey", key.GetProperty("type").GetString());
        Assert.Equal("header", key.GetProperty("in").GetString());
        Assert.Equal("X-API-Key", key.GetProperty("name").GetString());
    }
}
