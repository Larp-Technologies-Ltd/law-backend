namespace Law.Application.Library;

public interface IDocumentService
{
    Task<PagedResponse<DocumentListItemDto>> GetDocumentsAsync(
        string? countryCode,
        Guid? topicId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<DocumentDetailsDto?> GetDocumentByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
