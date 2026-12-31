namespace Law.Application.Library;

public sealed record ArticleEvidenceDto(
    string Claim,
    Guid DocumentId,
    string Excerpt,
    string SourceReference,
    ArticleEvidenceTextRangeDto TextRange);

public sealed record ArticleEvidenceTextRangeDto(int Start, int Length);

public sealed class ArticleEvidenceService(ArticleService articles, IArticleEvidenceReader reader)
{
    public async Task<IReadOnlyList<ArticleEvidenceDto>?> GetEvidenceAsync(
        string slug, string language, CancellationToken cancellationToken)
    {
        var article = await articles.GetArticleBySlugAsync(slug, language, cancellationToken);
        if (article is null)
            return null;

        var links = ArticleEvidenceMap.All.Where(link =>
            link.Slug == article.Slug && link.Language == article.Language &&
            !string.IsNullOrWhiteSpace(link.Claim) && !string.IsNullOrWhiteSpace(link.Excerpt) &&
            article.Body.Contains(link.Claim, StringComparison.Ordinal)).ToArray();
        if (links.Length == 0)
            return [];

        var ids = links.Select(link => link.DocumentId).Distinct().ToArray();
        var contents = await reader.GetVerifiedContentsAsync(ids, cancellationToken);
        var evidence = new List<ArticleEvidenceDto>();
        foreach (var link in links)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!contents.TryGetValue(link.DocumentId, out var content))
                continue;

            var start = content.IndexOf(link.Excerpt, StringComparison.Ordinal);
            if (start >= 0)
                evidence.Add(new(link.Claim, link.DocumentId, link.Excerpt, link.SourceReference,
                    new(start, link.Excerpt.Length)));
        }
        return evidence;
    }
}
