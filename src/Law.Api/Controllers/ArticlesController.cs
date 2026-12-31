using Law.Application.Library;
using Law.Api.Contracts;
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
        if (Request.SelectLanguage(language, out var code) is { } invalidLanguage)
            return BadRequest(invalidLanguage.ToApiError(code));
        if (Pagination.TryCreate(page, pageSize, out var pagination) is { } error)
            return BadRequest(error.ToApiError(code));
        return Ok(await articles.GetArticlesAsync(code, pagination!, cancellationToken));
    }

    [HttpGet("{slug}", Name = "GetLawArticle")]
    public async Task<ActionResult<ArticleDetailsDto>> GetArticleBySlug(
        [FromRoute] string slug,
        [FromQuery] string? language = null,
        CancellationToken cancellationToken = default)
    {
        if ((Request.SelectLanguage(language, out var code) ?? ArticleService.ValidateSlug(slug)) is { } error)
            return BadRequest(error.ToApiError(code));
        var article = await articles.GetArticleBySlugAsync(slug, code, cancellationToken);
        return article is null ? NotFound() : Ok(article);
    }

}
