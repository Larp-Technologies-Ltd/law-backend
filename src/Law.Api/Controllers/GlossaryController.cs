using Law.Application.Library;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

[ApiController]
[Route("api/glossary")]
public sealed class GlossaryController(GlossaryService glossary) : ControllerBase
{
    [HttpGet("scopes", Name = "ListLegalGlossaryScopes")]
    public async Task<ActionResult<IReadOnlyList<GlossaryScopeDto>>> GetScopes(
        CancellationToken cancellationToken = default)
    {
        return Ok(await glossary.GetScopesAsync(cancellationToken));
    }

    [HttpGet(Name = "ListLegalGlossaryTerms")]
    public async Task<ActionResult<PagedResponse<GlossaryTermDto>>> GetTerms(
        [FromQuery] string? country,
        [FromQuery] string? language,
        [FromQuery] string? q = null,
        [FromQuery] int page = Pagination.DefaultPage,
        [FromQuery] int pageSize = Pagination.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        return Ok(await glossary.GetTermsAsync(country, language, q, page, pageSize, cancellationToken));
    }

    [HttpGet("{id:guid}", Name = "GetLegalGlossaryTerm")]
    public async Task<ActionResult<GlossaryTermDto>> GetTermById(
        Guid id,
        [FromQuery] string? country,
        [FromQuery] string? language,
        CancellationToken cancellationToken = default)
    {
        var term = await glossary.GetTermByIdAsync(id, country, language, cancellationToken);
        return term is null ? NotFound() : Ok(term);
    }
}
