using Law.Application.Validation;
using Law.Domain.Entities;

namespace Law.Application.Library;

public sealed class ArticleService(IArticleReader articles)
{
    private const string DefaultLanguage = "en";

    public Task<PagedResponse<ArticleListItemDto>> GetArticlesAsync(
        string? language, int page, int pageSize, CancellationToken cancellationToken)
    {
        var validatedLanguage = ValidateLanguage(language);
        var pagination = new Pagination(page, pageSize);
        return articles.GetPagedAsync(validatedLanguage, pagination, cancellationToken);
    }

    public Task<ArticleDetailsDto?> GetArticleBySlugAsync(
        string slug, string? language, CancellationToken cancellationToken)
    {
        if (!Article.IsValidSlug(slug))
            throw new RequestValidationException("slug",
                $"Slug должен содержать от 1 до {Article.SlugMaxLength} строчных латинских букв, цифр и одиночных дефисов между сегментами.");

        return articles.GetBySlugAsync(slug, ValidateLanguage(language), cancellationToken);
    }

    private static string ValidateLanguage(string? language)
    {
        language = language?.Trim().ToLowerInvariant() ?? DefaultLanguage;
        if (!Article.IsSupportedLanguage(language))
            throw new RequestValidationException("language", "Допустимые языки статьи: uk, ru, en.");

        return language;
    }
}
