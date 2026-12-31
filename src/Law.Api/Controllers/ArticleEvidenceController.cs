using Law.Api.Contracts;
using Law.Application.Library;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

[ApiController]
[Route("api/articles")]
public sealed class ArticleEvidenceController(ArticleEvidenceService evidence) : ControllerBase
{
    [HttpGet("{slug}/evidence", Name = "GetArticleEvidence")]
    public async Task<ActionResult<IReadOnlyList<ArticleEvidenceDto>>> GetArticleEvidence(
        [FromRoute] string slug,
        [FromQuery] string? language = null,
        CancellationToken cancellationToken = default)
    {
        if ((Request.SelectLanguage(language, out var code) ?? ArticleService.ValidateSlug(slug)) is { } error)
            return BadRequest(error.ToApiError(code));
        var result = await evidence.GetEvidenceAsync(slug, code, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }
}
