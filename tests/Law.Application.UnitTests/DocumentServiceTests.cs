using Law.Application.Library;
using Law.Application.Validation;

namespace Law.Application.UnitTests;

public sealed class DocumentServiceTests
{
    [Theory]
    [InlineData(null, 0, 20, "page")]
    [InlineData(null, 1, 0, "pageSize")]
    [InlineData(null, 1, 101, "pageSize")]
    [InlineData(null, 21474838, 100, "page")]
    [InlineData("INVALID", 1, 20, "country")]
    public async Task InvalidRequest_IsRejectedBeforeReading(string? country, int page, int pageSize, string field)
    {
        var reader = new FakeDocumentReader();
        var service = new DocumentService(reader);

        var error = await Assert.ThrowsAsync<RequestValidationException>(
            () => service.GetDocumentsAsync(country, null, page, pageSize));

        Assert.Equal(field, error.Field);
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task GetDocuments_NormalizesFilterAndPassesPaginationAndCancellation()
    {
        var reader = new FakeDocumentReader();
        var service = new DocumentService(reader);
        var topic = Guid.NewGuid();
        using var cancellation = new CancellationTokenSource();

        var result = await service.GetDocumentsAsync(" ru ", topic, 2, 10, cancellation.Token);

        Assert.Equal("RU", reader.Filter!.Country!.Value);
        Assert.Equal(topic, reader.Filter.TopicId);
        Assert.Equal(10, reader.Pagination!.Offset);
        Assert.Equal(2, result.Page);
        Assert.Equal(10, result.PageSize);
        Assert.Equal(cancellation.Token, reader.CancellationToken);
    }

    [Fact]
    public void Pagination_AcceptsLargestSupportedOffset()
    {
        var pagination = new Pagination(int.MaxValue, 1);
        Assert.Equal(int.MaxValue - 1, pagination.Offset);
    }

    [Fact]
    public async Task EmptyId_DoesNotReadDatabase()
    {
        var reader = new FakeDocumentReader();
        var service = new DocumentService(reader);

        Assert.Null(await service.GetDocumentByIdAsync(Guid.Empty));
        Assert.Equal(0, reader.Calls);
    }
}
