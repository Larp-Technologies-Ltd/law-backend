namespace Law.Application.Library;

public sealed class DocumentService(IDocumentReader documents)
{
    public Task<PagedResponse<DocumentListItemDto>> GetDocumentsAsync(
        string? countryCode,
        Guid? topicId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var pagination = new Pagination(page, pageSize);
        var filter = DocumentFilter.Create(countryCode, topicId);
        return documents.GetPagedAsync(filter, pagination, cancellationToken);
    }

    public Task<DocumentDetailsDto?> GetDocumentByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return id == Guid.Empty
            ? Task.FromResult<DocumentDetailsDto?>(null)
            : documents.GetByIdAsync(id, cancellationToken);
    }
}
