namespace Law.Application.Library;

public interface IArticleSearch
{
    Task<IReadOnlyList<RelatedArticle>> FindAsync(
        string question, string language, CancellationToken cancellationToken);
}
