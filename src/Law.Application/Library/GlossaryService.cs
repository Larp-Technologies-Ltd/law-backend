using Law.Application.Validation;
using Law.Domain.Entities;

namespace Law.Application.Library;

public sealed class GlossaryService(IGlossaryReader glossary)
{
    public Task<IReadOnlyList<GlossaryScopeDto>> GetScopesAsync(CancellationToken cancellationToken = default) =>
        glossary.GetScopesAsync(cancellationToken);

    public Task<PagedResponse<GlossaryTermDto>> GetTermsAsync(
        string? country,
        string? language,
        string? q,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var filter = new GlossaryFilter(country, language);
        var pagination = new Pagination(page, pageSize);
        var search = q?.Trim();
        if (search is { Length: > GlossaryTerm.TermMaxLength })
            throw new RequestValidationException("q", $"Поисковый запрос не должен превышать {GlossaryTerm.TermMaxLength} символов.");
        if (search?.Contains('\0') == true)
            throw new RequestValidationException("q", "Поисковый запрос содержит нулевой символ.");

        return glossary.GetPagedAsync(filter, search, pagination, cancellationToken);
    }

    public Task<GlossaryTermDto?> GetTermByIdAsync(
        Guid id, string? country, string? language, CancellationToken cancellationToken = default)
    {
        var filter = new GlossaryFilter(country, language);
        return glossary.GetByIdAsync(id, filter, cancellationToken);
    }
}
