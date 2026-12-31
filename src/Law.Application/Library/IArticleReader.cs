namespace Law.Application.Library;

public interface IArticleReader
{
    Task<PagedResponse<ArticleListItemDto>> GetPagedAsync(
        string language, Pagination pagination, CancellationToken cancellationToken);

    Task<ArticleDetailsDto?> GetBySlugAsync(string slug, string language, CancellationToken cancellationToken);
}
