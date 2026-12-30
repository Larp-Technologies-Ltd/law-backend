using Law.Application.Library;
using Law.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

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
                new TopicDto(document.Topic.Id, document.Topic.Name))
            {
                ActId = document.ActId ?? document.Id,
                Version = document.Version
            })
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
                    .ToArray())
            {
                ActId = document.ActId ?? document.Id,
                Version = document.Version,
                ContentSha256 = document.ContentSha256,
                PublicationUrl = document.PublicationUrl,
                PublishedAt = document.PublishedAt,
                IsSelected = document.IsSelected
            })
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RetrievedSource>> FindRelevantSourcesAsync(
        DocumentFilter filter, string question, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        var terms = QuestionTerms.CreateQuery(question, filter.Country?.Value);
        if (terms.Length == 0)
            return [];

        // Rank every eligible fragment before applying the limit; never filter by
        // recency first, which would discard relevant older legislation.
        const string template = """
            WITH query AS (SELECT websearch_to_tsquery(__CONFIG__, @terms) AS q),
            matches AS (
                SELECT f."DocumentId", f."Text", f."Ordinal",
                       (SELECT count(*) FROM unnest(@term_items) AS term
                        WHERE f.__VECTOR__ @@ plainto_tsquery(__CONFIG__, term)) AS matched_terms,
                       ts_rank_cd(f.__VECTOR__, query.q) AS rank, d."CreatedAtUtc"
                FROM "DocumentSearchFragments" f
                JOIN "LegalDocuments" d ON d."Id" = f."DocumentId"
                JOIN "Countries" c ON c."Id" = d."CountryId"
                CROSS JOIN query
                WHERE f.__VECTOR__ @@ query.q
                  AND d."IsSelected"
                  AND (@country IS NULL OR c."Code" = @country)
                  AND (@topic IS NULL OR d."TopicId" = @topic)
            ),
            ranked AS (
                SELECT *, row_number() OVER (
                    PARTITION BY "DocumentId"
                    ORDER BY matched_terms DESC, rank DESC, "Ordinal"
                ) AS rn FROM matches
            )
            SELECT "DocumentId", "Text" FROM ranked
            WHERE rn = 1
            ORDER BY matched_terms DESC, rank DESC, "CreatedAtUtc" DESC, "DocumentId"
            LIMIT @limit
            """;
        // Static SQL fragments, never user input. Ukrainian uses an approximate
        // stemmer; other languages retain PostgreSQL's language-neutral config.
        var isUkrainian = filter.Country?.Value == "UA";
        var sql = template
            .Replace("__CONFIG__", isUkrainian ? "'russian'" : "'simple'", StringComparison.Ordinal)
            .Replace("__VECTOR__", isUkrainian ? "\"SearchVectorSlavic\"" : "\"SearchVector\"", StringComparison.Ordinal);
        var matches = await context.Database.SqlQueryRaw<FragmentMatch>(
            sql,
            new NpgsqlParameter("terms", NpgsqlDbType.Text) { Value = terms },
            new NpgsqlParameter("term_items", NpgsqlDbType.Array | NpgsqlDbType.Text)
                { Value = terms.Split(" OR ", StringSplitOptions.RemoveEmptyEntries) },
            new NpgsqlParameter("country", NpgsqlDbType.Text) { Value = (object?)filter.Country?.Value ?? DBNull.Value },
            new NpgsqlParameter("topic", NpgsqlDbType.Uuid) { Value = (object?)filter.TopicId ?? DBNull.Value },
            new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = limit })
            .ToArrayAsync(cancellationToken);

        var ids = matches.Select(match => match.DocumentId).ToArray();
        var documents = await context.LegalDocuments.AsNoTracking()
            .Include(document => document.LawSources)
            .Where(document => document.IsSelected && ids.Contains(document.Id))
            .ToDictionaryAsync(document => document.Id, cancellationToken);

        // A document can be deselected, changed, or deleted between the two reads.
        // Never pair an old excerpt with a different version of its document.
        return matches.Where(match => documents.TryGetValue(match.DocumentId, out var document)
                && document.Content?.Contains(match.Text, StringComparison.Ordinal) == true)
            .Select(match => new RetrievedSource(documents[match.DocumentId], LimitExcerpt(match.Text)))
            .ToArray();
    }

    private static string LimitExcerpt(string text)
    {
        var excerpt = text.Trim();
        const int maxLength = 2048;
        if (excerpt.Length <= maxLength)
            return excerpt;

        var length = maxLength;
        if (char.IsHighSurrogate(excerpt[length - 1]) && char.IsLowSurrogate(excerpt[length]))
            length--;
        return excerpt[..length];
    }

    private sealed class FragmentMatch
    {
        public Guid DocumentId { get; set; }
        public string Text { get; set; } = null!;
    }

    private IQueryable<LegalDocument> FilteredDocuments(DocumentFilter filter)
    {
        var query = context.LegalDocuments.AsNoTracking().Where(document => document.IsSelected);

        if (filter.Country is not null)
            query = query.Where(document => document.Country.Code == filter.Country);

        if (filter.TopicId.HasValue)
            query = query.Where(document => document.TopicId == filter.TopicId.Value);

        return query;
    }

    private static IOrderedQueryable<LegalDocument> NewestFirst(IQueryable<LegalDocument> query) =>
        query.OrderByDescending(document => document.CreatedAtUtc).ThenBy(document => document.Id);
}
