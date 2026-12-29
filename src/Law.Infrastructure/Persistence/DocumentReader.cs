using Law.Application.Library;
using Law.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Law.Infrastructure.Persistence;

public sealed class DocumentReader(AppDbContext context) : IDocumentReader
{
    public async Task<PagedResponse<DocumentListItemDto>> GetPagedAsync(
        DocumentFilter filter,
        Pagination pagination,
        CancellationToken cancellationToken = default)
    {
        var query = FilteredDocuments(filter);
        var total = await query.CountAsync(cancellationToken);

        // Project before materialization: a list must not load megabytes of document content.
        var items = await NewestFirst(query)
            .Skip(pagination.Offset)
            .Take(pagination.PageSize)
            .Select(document => new DocumentListItemDto(
                document.Id,
                document.Title.Value,
                document.Type,
                document.Description,
                document.AdoptedAt,
                document.EffectiveFrom,
                document.EffectiveTo,
                new CountryDto(document.Country.Id, document.Country.Code.Value, document.Country.Name,
                    document.Country.NativeName, document.Country.Flag, document.Country.OfficialLanguage),
                new TopicDto(document.Topic.Id, document.Topic.Name)))
            .ToArrayAsync(cancellationToken);

        return new PagedResponse<DocumentListItemDto>(items, total, pagination.Page, pagination.PageSize);
    }

    public Task<DocumentDetailsDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return context.LegalDocuments
            .AsNoTracking()
            .Where(document => document.Id == id)
            .Select(document => new DocumentDetailsDto(
                document.Id,
                document.Title.Value,
                document.Type,
                document.Description,
                document.Content,
                document.AdoptedAt,
                document.EffectiveFrom,
                document.EffectiveTo,
                new CountryDto(document.Country.Id, document.Country.Code.Value, document.Country.Name,
                    document.Country.NativeName, document.Country.Flag, document.Country.OfficialLanguage),
                new TopicDto(document.Topic.Id, document.Topic.Name),
                document.LawSources
                    .OrderBy(source => source.Name)
                    .ThenBy(source => source.Id)
                    .Select(source => new LawSourceDto(
                        source.Id, source.Name, source.Url, source.Type, source.PublishedAt, source.Description,
                        source.Title, source.Publisher))
                    .ToArray()))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LegalDocument>> GetSourcesAsync(
        DocumentFilter filter,
        int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        return await NewestFirst(FilteredDocuments(filter))
            .Take(limit)
            .ToArrayAsync(cancellationToken);
    }

    private IQueryable<LegalDocument> FilteredDocuments(DocumentFilter filter)
    {
        var query = context.LegalDocuments.AsNoTracking();

        if (filter.Country is not null)
            query = query.Where(document => document.Country.Code == filter.Country);

        if (filter.TopicId.HasValue)
            query = query.Where(document => document.TopicId == filter.TopicId.Value);

        return query;
    }

    private static IOrderedQueryable<LegalDocument> NewestFirst(IQueryable<LegalDocument> query) =>
        query.OrderByDescending(document => document.CreatedAtUtc).ThenBy(document => document.Id);
}
