using Law.Application.Validation;
using Law.Domain.Entities;

namespace Law.Application.Library;

public sealed class GlossaryService(IGlossaryReader glossary)
{
    public Task<IReadOnlyList<GlossaryScopeDto>> GetScopesAsync(CancellationToken cancellationToken = default) =>
        glossary.GetScopesAsync(cancellationToken);

    public static ValidationFailure? ValidateSearch(string? search)
    {
        if (search is { Length: > GlossaryTerm.TermMaxLength })
            return new("q", ValidationError.QueryLength, GlossaryTerm.TermMaxLength);
        return search?.Contains('\0') == true ? new("q", ValidationError.QueryNullCharacter) : null;
    }

    public Task<PagedResponse<GlossaryTermDto>> GetTermsAsync(
        GlossaryFilter filter, string? search, Pagination pagination, CancellationToken cancellationToken = default)
        => glossary.GetPagedAsync(filter, search, pagination, cancellationToken);

    public Task<GlossaryTermDto?> GetTermByIdAsync(
        Guid id, GlossaryFilter filter, CancellationToken cancellationToken = default)
    {
        return glossary.GetByIdAsync(id, filter, cancellationToken);
    }
}
