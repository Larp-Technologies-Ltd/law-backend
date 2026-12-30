using System.Linq.Expressions;
using Law.Application.Library;
using Law.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Law.Infrastructure.Persistence;

public sealed class GlossaryReader(AppDbContext context) : IGlossaryReader
{
    private static readonly Expression<Func<GlossaryTerm, GlossaryTermDto>> ToDto =
        term => new GlossaryTermDto(term.Id, term.Term, term.Definition, term.Country!.Code.Value, term.Language!)
        {
            SourceUrl = term.SourceUrl,
            SourceReference = term.SourceReference
        };

    public async Task<IReadOnlyList<GlossaryScopeDto>> GetScopesAsync(CancellationToken cancellationToken = default)
    {
        // Keep the EF-mapped country code for DISTINCT and ORDER BY; unwrap it in the final projection.
        return await context.GlossaryTerms.AsNoTracking()
            .Where(term => term.CountryId != null && term.Language != null)
            .Select(term => new { term.Country!.Code, Language = term.Language! })
            .Distinct()
            .OrderBy(scope => scope.Code)
            .ThenBy(scope => scope.Language)
            .Select(scope => new GlossaryScopeDto(scope.Code.Value, scope.Language))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<PagedResponse<GlossaryTermDto>> GetPagedAsync(
        GlossaryFilter filter, string? search, Pagination pagination, CancellationToken cancellationToken = default)
    {
        var query = FilteredTerms(filter);
        if (!string.IsNullOrEmpty(search))
        {
            var escaped = search.Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);
            var pattern = $"%{escaped}%";
            query = query.Where(term => EF.Functions.ILike(term.Term, pattern, "\\"));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(term => term.Term).ThenBy(term => term.Id)
            .Skip(pagination.Offset)
            .Take(pagination.PageSize)
            .Select(ToDto)
            .ToArrayAsync(cancellationToken);

        return new PagedResponse<GlossaryTermDto>(items, total, pagination.Page, pagination.PageSize);
    }

    public Task<GlossaryTermDto?> GetByIdAsync(
        Guid id, GlossaryFilter filter, CancellationToken cancellationToken = default)
    {
        return FilteredTerms(filter)
            .Where(term => term.Id == id)
            .Select(ToDto)
            .SingleOrDefaultAsync(cancellationToken);
    }

    private IQueryable<GlossaryTerm> FilteredTerms(GlossaryFilter filter) =>
        context.GlossaryTerms.AsNoTracking()
            .Where(term => term.Country!.Code == filter.Country && term.Language == filter.Language);
}
