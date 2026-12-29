using Law.Domain.Entities;

namespace Law.Application.Library;

public interface IDocumentRepository
{
    Task<(IReadOnlyList<LegalDocument> Items, int Total)> GetPagedAsync(
        string? countryCode,
        Guid? topicId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<LegalDocument?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
