using Law.Domain.Entities;

namespace Law.Application.Library;

/// <summary>Read-only persistence port; queries are filtered and bounded before materialization.</summary>
public interface IDocumentReader
{
    Task<PagedResponse<DocumentListItemDto>> GetPagedAsync(
        DocumentFilter filter,
        Pagination pagination,
        CancellationToken cancellationToken = default);

    Task<DocumentDetailsDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LegalDocument>> GetSourcesAsync(
        DocumentFilter filter,
        int limit,
        CancellationToken cancellationToken = default);
}
