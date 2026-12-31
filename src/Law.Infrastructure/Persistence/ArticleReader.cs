using Law.Application.Library;
using Microsoft.EntityFrameworkCore;

namespace Law.Infrastructure.Persistence;

public sealed class ArticleReader(AppDbContext context) : IArticleReader
{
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
