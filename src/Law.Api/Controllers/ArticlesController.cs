using Law.Application.Library;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

[ApiController]
[Route("api/articles")]
public sealed class ArticlesController(ArticleService articles) : ControllerBase
{
    [HttpGet(Name = "ListLawArticles")]
    public async Task<ActionResult<PagedResponse<ArticleListItemDto>>> GetArticles(
        [FromQuery] string? language = null,
        [FromQuery] int page = Pagination.DefaultPage,
        [FromQuery] int pageSize = Pagination.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        return Ok(await articles.GetArticlesAsync(
            DistinguishBlankLanguage(language), page, pageSize, cancellationToken));
    }

    [HttpGet("{slug}", Name = "GetLawArticle")]
    public async Task<ActionResult<ArticleDetailsDto>> GetArticleBySlug(
        [FromRoute] string slug,
        [FromQuery] string? language = null,
        CancellationToken cancellationToken = default)
    {
        var article = await articles.GetArticleBySlugAsync(
            slug, DistinguishBlankLanguage(language), cancellationToken);
        return article is null ? NotFound() : Ok(article);
    }

    // MVC binds both a missing value and an explicitly blank query value as null.
    private string? DistinguishBlankLanguage(string? language) =>
        language ?? (Request.Query.ContainsKey("language") ? string.Empty : null);
}
