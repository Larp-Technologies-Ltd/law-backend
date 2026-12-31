using Law.Application.Validation;
using Law.Domain.Entities;

namespace Law.Application.Library;

public sealed class ArticleService(IArticleReader articles)
{
    public Task<PagedResponse<ArticleListItemDto>> GetArticlesAsync(
        string language, Pagination pagination, CancellationToken cancellationToken)
    {
        return articles.GetPagedAsync(language, pagination, cancellationToken);
    }

    public static ValidationFailure? ValidateSlug(string slug) => Article.IsValidSlug(slug)
        ? null : new("slug", ValidationError.ArticleSlug, Article.SlugMaxLength);

    public Task<ArticleDetailsDto?> GetArticleBySlugAsync(
        string slug, string language, CancellationToken cancellationToken)
    {
        return articles.GetBySlugAsync(slug, language, cancellationToken);
    }
}
