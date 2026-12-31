namespace Law.Application.Library;

public sealed class DocumentService(IDocumentReader documents)
{
    public Task<PagedResponse<DocumentListItemDto>> GetDocumentsAsync(
        DocumentFilter filter,
        Pagination pagination,
        CancellationToken cancellationToken = default)
    {
        return documents.GetPagedAsync(filter, pagination, cancellationToken);
    }

    public Task<DocumentDetailsDto?> GetDocumentByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return id == Guid.Empty
            ? Task.FromResult<DocumentDetailsDto?>(null)
            : documents.GetByIdAsync(id, cancellationToken);
    }
}
