using Law.Application.Library;
using Law.Domain.Entities;

namespace Law.Application.UnitTests;

public class DocumentServiceTests
{
    [Fact]
    public async Task GetDocumentsAsync_ValidatesPagination()
    {
        var repository = new FakeDocumentRepository();
        var service = new DocumentService(repository);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetDocumentsAsync(null, null, 0, 20));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetDocumentsAsync(null, null, 1, 0));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetDocumentsAsync(null, null, 1, 101));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetDocumentsAsync(null, null, 21474838, 100));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetDocumentsAsync("INVALID", null, 1, 20));

        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task GetDocumentsAsync_NormalizesCountryAndMapsList()
    {
        var country = Country.Create("Russia", "RU");
        var topic = Topic.Create("Civil law");
        var document = LegalDocument.Create("Civil Code", country, topic, "Code", "Description");
        var repository = new FakeDocumentRepository
        {
            Items = new[] { document },
            Total = 1
        };
        var service = new DocumentService(repository);

        var result = await service.GetDocumentsAsync(" ru ", topic.Id, 2, 10);

        Assert.Equal("RU", repository.LastCountryCode);
        Assert.Equal(topic.Id, repository.LastTopicId);
        Assert.Equal(2, result.Page);
        Assert.Equal(10, result.PageSize);
        Assert.Equal(1, result.Total);
        var item = Assert.Single(result.Items);
        Assert.Equal(document.Id, item.Id);
        Assert.Equal("Civil Code", item.Title);
        Assert.Equal("Code", item.Type);
        Assert.Equal("RU", item.Country.Code);
        Assert.Equal("Civil law", item.Topic.Name);
    }

    [Fact]
    public async Task GetDocumentByIdAsync_ReturnsDetailsOrNull()
    {
        var country = Country.Create("Russia", "RU");
        var topic = Topic.Create("Civil law");
        var document = LegalDocument.Create(
            "Civil Code",
            country,
            topic,
            "Code",
            content: "Full content",
            adoptedAt: new DateOnly(1994, 11, 30));
        var source = LawSource.Create("Portal", "https://pravo.gov.ru", "Official");
        document.AddLawSource(source);
        var repository = new FakeDocumentRepository();
        var service = new DocumentService(repository);

        Assert.Null(await service.GetDocumentByIdAsync(Guid.Empty));
        Assert.Null(await service.GetDocumentByIdAsync(Guid.NewGuid()));

        repository.Document = document;
        var result = await service.GetDocumentByIdAsync(document.Id);

        Assert.NotNull(result);
        Assert.Equal("Full content", result!.Content);
        Assert.Equal(new DateOnly(1994, 11, 30), result.AdoptedAt);
        var sourceDto = Assert.Single(result.LawSources);
        Assert.Equal("Portal", sourceDto.Name);
        Assert.Equal("https://pravo.gov.ru", sourceDto.Url);
    }

    private sealed class FakeDocumentRepository : IDocumentRepository
    {
        public int Calls { get; private set; }

        public IReadOnlyList<LegalDocument> Items { get; init; } = Array.Empty<LegalDocument>();

        public int Total { get; init; }

        public LegalDocument? Document { get; set; }

        public string? LastCountryCode { get; private set; }

        public Guid? LastTopicId { get; private set; }

        public Task<(IReadOnlyList<LegalDocument> Items, int Total)> GetPagedAsync(
            string? countryCode,
            Guid? topicId,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            LastCountryCode = countryCode;
            LastTopicId = topicId;
            return Task.FromResult((Items, Total));
        }

        public Task<LegalDocument?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Document?.Id == id ? Document : null);
        }
    }
}
