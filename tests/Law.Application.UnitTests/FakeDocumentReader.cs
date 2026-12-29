using Law.Application.Library;

namespace Law.Application.UnitTests;

internal sealed class FakeDocumentReader : IDocumentReader
{
    public int Calls { get; private set; }
    public DocumentFilter? Filter { get; private set; }
    public Pagination? Pagination { get; private set; }
    public CancellationToken CancellationToken { get; private set; }
    public int SourceLimit { get; private set; }
    public IReadOnlyList<RetrievedSource> Sources { get; init; } = [];
    public string? Question { get; private set; }

    public Task<PagedResponse<DocumentListItemDto>> GetPagedAsync(
        DocumentFilter filter, Pagination pagination, CancellationToken cancellationToken = default)
    {
        Calls++;
        Filter = filter;
        Pagination = pagination;
        CancellationToken = cancellationToken;
        return Task.FromResult(new PagedResponse<DocumentListItemDto>([], 0, pagination.Page, pagination.PageSize));
    }

    public Task<DocumentDetailsDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Calls++;
        return Task.FromResult<DocumentDetailsDto?>(null);
    }

    public Task<IReadOnlyList<RetrievedSource>> FindRelevantSourcesAsync(
        DocumentFilter filter, string question, int limit, CancellationToken cancellationToken = default)
    {
        Calls++;
        Filter = filter;
        Question = question;
        SourceLimit = limit;
        CancellationToken = cancellationToken;
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Sources);
    }
}
