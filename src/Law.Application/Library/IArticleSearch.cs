namespace Law.Application.Library;

public interface IArticleSearch
{
    Task<IReadOnlyList<RelatedArticle>> FindAsync(
        string question, string language, CancellationToken cancellationToken);
}

public sealed record RelatedArticle(string Slug, string Language, string Title, string Excerpt,
    string SourceUrl, string SourceReference);
