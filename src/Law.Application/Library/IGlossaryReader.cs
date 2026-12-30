namespace Law.Application.Library;

public interface IGlossaryReader
{
    Task<IReadOnlyList<GlossaryScopeDto>> GetScopesAsync(CancellationToken cancellationToken = default);

    Task<PagedResponse<GlossaryTermDto>> GetPagedAsync(
        GlossaryFilter filter, string? search, Pagination pagination, CancellationToken cancellationToken = default);

    Task<GlossaryTermDto?> GetByIdAsync(
        Guid id, GlossaryFilter filter, CancellationToken cancellationToken = default);
}
