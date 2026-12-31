using System.Text.RegularExpressions;
using Law.Application.Library;
using Microsoft.EntityFrameworkCore;

namespace Law.Infrastructure.Persistence;

public sealed partial class ArticleReader(AppDbContext context) : IArticleReader, IArticleSearch
{
    private const string UrlPattern = @"(https?://|www\.)\S+";

    [GeneratedRegex(UrlPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Url();

    public async Task<IReadOnlyList<RelatedArticle>> FindAsync(
        string question, string language, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var query = QuestionTerms.CreateQuery(Url().Replace(question, " "), "UA");
        var terms = string.Join(" OR ", query.Split(" OR ", StringSplitOptions.RemoveEmptyEntries)
            .Where(term => term.Any(char.IsLetter) && term is not
                ("як" or "чи" or "де" or "це" or "на" or "до" or "за" or "від" or "та" or "або"
                or "по" or "из" or "ли" or "для" or "украины" or "украине" or "can" or "do")));
        if (terms.Length == 0)
            return [];

        // Approximate Ukrainian inflection with the same stemmer as DocumentReader.
        var config = language == "en" ? "english" : "russian";
        var publications = UkrainianSources.All.Select(source => source.Url).ToArray();
        return await context.Database.SqlQuery<RelatedArticle>($"""
            WITH search AS (
                SELECT {config}::regconfig AS cfg, websearch_to_tsquery({config}::regconfig, {terms}) AS q
            ), candidates AS (
                SELECT a.*, s.q, s.cfg,
                    setweight(to_tsvector(s.cfg, regexp_replace(a."Title", {UrlPattern}, ' ', 'gi')), 'A') ||
                    setweight(to_tsvector(s.cfg, regexp_replace(a."Summary", {UrlPattern}, ' ', 'gi')), 'B') ||
                    setweight(to_tsvector(s.cfg, regexp_replace(a."Body", {UrlPattern}, ' ', 'gi')), 'C') AS vector
                FROM "Articles" a CROSS JOIN search s
                WHERE a."Language" = {language} AND a."SourceUrl" = ANY({publications})
            ), ranked AS (
                SELECT *, ts_rank_cd(vector, q) AS score FROM candidates
                WHERE vector @@ q ORDER BY score DESC, "Slug" LIMIT 3
            )
            SELECT "Slug", "Language", "Title", "SourceUrl", "SourceReference",
                   CASE WHEN length("Body") <= 1600 THEN "Body" ELSE (
                       SELECT substr("Body", pos, 1600)
                       FROM generate_series(1, length("Body"), 1200) AS pos
                       ORDER BY ts_rank_cd(to_tsvector(cfg, regexp_replace(
                           substr("Body", pos, 1600), {UrlPattern}, ' ', 'gi')), q) DESC, pos
                       LIMIT 1
                   ) END AS "Excerpt"
            FROM ranked ORDER BY score DESC, "Slug"
            """).ToArrayAsync(cancellationToken);
    }

    public async Task<PagedResponse<ArticleListItemDto>> GetPagedAsync(
        string language, Pagination pagination, CancellationToken cancellationToken)
    {
        var query = context.Articles.AsNoTracking().Where(article => article.Language == language);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(article => article.Slug)
            .Skip(pagination.Offset)
            .Take(pagination.PageSize)
            .Select(article => new ArticleListItemDto(article.Slug, article.Language, article.Title, article.Summary))
            .ToArrayAsync(cancellationToken);

        return new PagedResponse<ArticleListItemDto>(items, total, pagination.Page, pagination.PageSize);
    }

    public Task<ArticleDetailsDto?> GetBySlugAsync(string slug, string language, CancellationToken cancellationToken)
    {
        return context.Articles.AsNoTracking()
            .Where(article => article.Slug == slug && article.Language == language)
            .Select(article => new ArticleDetailsDto(article.Slug, article.Language, article.Title, article.Summary,
                article.Body, article.SourceUrl, article.SourceReference))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
