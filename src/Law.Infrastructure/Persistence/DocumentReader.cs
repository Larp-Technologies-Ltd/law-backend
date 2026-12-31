using System.Data;
using Law.Application.Library;
using Law.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace Law.Infrastructure.Persistence;

public sealed class DocumentReader(AppDbContext context) : IDocumentReader
{
    // Must match the stride in law_refresh_document_fragments.
    private const int FragmentStride = 1600;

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
            .AsSplitQuery()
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
                       ((d."PublicationUrl" = @publication_url AND d."ContentSha256" = @publication_hash)
                         OR (d."PublicationUrl" = @law_url AND d."ContentSha256" = @law_hash)
                         OR (d."PublicationUrl" = @appeals_url AND d."ContentSha256" = @appeals_hash)
                         OR (d."PublicationUrl" = @personal_url AND d."ContentSha256" = @personal_hash)) IS TRUE AS snapshot_match,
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
            SELECT "DocumentId", "Text", "Ordinal" FROM ranked
            WHERE rn = 1
            ORDER BY matched_terms DESC, snapshot_match DESC NULLS LAST, rank DESC, "CreatedAtUtc" DESC, "DocumentId"
            LIMIT @limit
            """;
        // Static SQL fragments, never user input. Ukrainian uses an approximate
        // stemmer; other languages retain PostgreSQL's language-neutral config.
        var isUkrainian = filter.Country?.Value == "UA";
        var sql = template
            .Replace("__CONFIG__", isUkrainian ? "'russian'" : "'simple'", StringComparison.Ordinal)
            .Replace("__VECTOR__", isUkrainian ? "\"SearchVectorSlavic\"" : "\"SearchVector\"", StringComparison.Ordinal);

        // Rank and load documents from the same snapshot, even during a revision switch.
        await using var snapshot = await context.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var matches = await context.Database.SqlQueryRaw<FragmentMatch>(
            sql,
            new NpgsqlParameter("terms", NpgsqlDbType.Text) { Value = terms },
            new NpgsqlParameter("term_items", NpgsqlDbType.Array | NpgsqlDbType.Text)
                { Value = terms.Split(" OR ", StringSplitOptions.RemoveEmptyEntries) },
            new NpgsqlParameter("publication_url", NpgsqlDbType.Text) { Value = VerifiedPublication.Url },
            new NpgsqlParameter("publication_hash", NpgsqlDbType.Text) { Value = VerifiedPublication.Sha256 },
            new NpgsqlParameter("law_url", NpgsqlDbType.Text) { Value = VerifiedPublication.InformationLawUrl },
            new NpgsqlParameter("law_hash", NpgsqlDbType.Text) { Value = VerifiedPublication.InformationLawSha256 },
            new NpgsqlParameter("appeals_url", NpgsqlDbType.Text) { Value = VerifiedPublication.AppealsLawUrl },
            new NpgsqlParameter("appeals_hash", NpgsqlDbType.Text) { Value = VerifiedPublication.AppealsLawSha256 },
            new NpgsqlParameter("personal_url", NpgsqlDbType.Text) { Value = VerifiedPublication.PersonalDataLawUrl },
            new NpgsqlParameter("personal_hash", NpgsqlDbType.Text) { Value = VerifiedPublication.PersonalDataLawSha256 },
            new NpgsqlParameter("country", NpgsqlDbType.Text) { Value = (object?)filter.Country?.Value ?? DBNull.Value },
            new NpgsqlParameter("topic", NpgsqlDbType.Uuid) { Value = (object?)filter.TopicId ?? DBNull.Value },
            new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = limit })
            .ToArrayAsync(cancellationToken);

        var ids = matches.Select(match => match.DocumentId).ToArray();
        var documents = await context.LegalDocuments.AsNoTracking().AsSplitQuery()
            .Include(document => document.LawSources)
            .Where(document => document.IsSelected && ids.Contains(document.Id))
            .ToDictionaryAsync(document => document.Id, cancellationToken);
        await snapshot.CommitAsync(cancellationToken);

        var sources = new List<RetrievedSource>(matches.Length);
        foreach (var match in matches)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!documents.TryGetValue(match.DocumentId, out var document) || document.Content is not { } content)
                continue;

            // Content can change between reads. Verify the entire fragment at its
            // original position, not just that its text occurs elsewhere.
            var start = GetFragmentStart(content.AsSpan(), match.Ordinal);
            if (start < 0 || match.Text.Length > content.Length - start ||
                !content.AsSpan(start, match.Text.Length).SequenceEqual(match.Text.AsSpan()))
                continue;

            var excerpt = LimitExcerpt(match.Text, out var leadingWhitespace);
            sources.Add(new RetrievedSource(document, excerpt)
            {
                // A legacy document can still change under the same ID while AI is responding.
                ExcerptStart = document.ActId.HasValue ? start + leadingWhitespace : null
            });
        }
        return sources.ToArray();
    }

    private static int GetFragmentStart(ReadOnlySpan<char> content, int ordinal)
    {
        // PostgreSQL counts code points; .NET and the API range count UTF-16 code units.
        var remaining = (long)ordinal * FragmentStride;
        if (remaining < 0 || remaining > content.Length)
            return -1;
        if (remaining == 0)
            return 0;

        var start = 0;
        foreach (var rune in content.EnumerateRunes())
        {
            start += rune.Utf16SequenceLength;
            if (--remaining == 0)
                return start;
        }
        return -1;
    }

    private static string LimitExcerpt(string text, out int leadingWhitespace)
    {
        var excerpt = text.AsSpan().TrimStart();
        leadingWhitespace = text.Length - excerpt.Length;
        excerpt = excerpt.TrimEnd();
        const int maxLength = 2048;
        if (excerpt.Length <= maxLength)
            return excerpt.Length == text.Length ? text : excerpt.ToString();

        var length = maxLength;
        if (char.IsHighSurrogate(excerpt[length - 1]) && char.IsLowSurrogate(excerpt[length]))
            length--;
        return excerpt[..length].ToString();
    }

    private sealed class FragmentMatch
    {
        public Guid DocumentId { get; set; }
        public string Text { get; set; } = null!;
        public int Ordinal { get; set; }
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
